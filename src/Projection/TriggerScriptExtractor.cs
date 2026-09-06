using System.Xml;
using Maple2.File.Ingest.Etf;
using Maple2.File.Ingest.Utils;
using Maple2.File.IO;
using Maple2.File.IO.Crypto.Common;
using M2dXmlGenerator;
using static Maple2.File.Ingest.Projection.Doc;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Parses the client's per-map trigger scripts (trigger/&lt;xblock&gt;/&lt;name&gt;.xml)
/// into structured documents for the ms2ex trigger runtime: states carrying
/// on-enter/on-exit actions plus ordered conditions (name, arguments,
/// transition target, inline actions). Imported state libraries are merged
/// in, feature-gated nodes are dropped, and localized function names are
/// translated to their canonical english snake_case. Function arguments
/// stay verbatim (positional arg1..N or named); interpreting them is the
/// runtime's job per function.
/// </summary>
public static class TriggerScriptExtractor {
    public static Dictionary<string, EtfMap> Extract(M2dReader xmlReader) {
        var scriptsByFolder = new Dictionary<string, Dictionary<string, EtfMap>>(StringComparer.Ordinal);
        int importCount = 0;
        int mergedCount = 0;

        foreach (PackFileEntry file in xmlReader.Files.Where(f => f.Name.StartsWith("trigger/"))) {
            string relative = file.Name["trigger/".Length..];
            string[] parts = relative.Split('/');
            if (parts.Length < 2) continue;

            string folder = parts[0];
            string name = Path.GetFileNameWithoutExtension(relative);

            XmlDocument doc;
            try {
                doc = LoadNormalized(xmlReader, file, out int imported, out int merged);
                if (imported > 0) {
                    importCount++;
                    mergedCount += merged;
                }
            } catch (Exception ex) {
                Console.WriteLine($"Warning: failed to parse {file.Name}: {ex.Message}");
                continue;
            }

            if (!scriptsByFolder.TryGetValue(folder, out Dictionary<string, EtfMap>? byName)) {
                byName = scriptsByFolder[folder] = new Dictionary<string, EtfMap>(StringComparer.Ordinal);
            }
            byName[name] = ProjectScript(doc);
        }

        var docs = new Dictionary<string, EtfMap>(StringComparer.Ordinal);
        if (importCount > 0) {
            Console.WriteLine($"Trigger scripts with imports: {importCount} ({mergedCount} states merged)");
        }
        foreach ((string folder, Dictionary<string, EtfMap> byName) in scriptsByFolder) {
            var scripts = new EtfMap();
            foreach ((string scriptName, EtfMap script) in byName) {
                scripts.Add(scriptName, script);
            }

            var doc = new EtfMap();
            doc.Add(A("scripts"), scripts);
            docs[folder] = doc;
        }

        return docs;
    }

    private static XmlDocument LoadNormalized(M2dReader xmlReader, PackFileEntry file, out int importedCount, out int mergedCount) {
        XmlDocument doc = xmlReader.GetXmlDocument(file);

        Dictionary<string, XmlNode> importedStates = LoadImportedStates(xmlReader, doc);
        importedCount = importedStates.Count;
        int before = doc.SelectNodes("//state")!.Count;
        MergeImportedStates(doc, importedStates);
        mergedCount = doc.SelectNodes("//state")!.Count - before;
        DropDisabledFeatures(doc);
        NormalizeNames(doc);

        return doc;
    }

    // <import path="..."/> pulls shared state libraries in; states already
    // present in the script win over imported ones
    private static Dictionary<string, XmlNode> LoadImportedStates(M2dReader xmlReader, XmlDocument doc) {
        var importedStates = new Dictionary<string, XmlNode>(StringComparer.Ordinal);

        foreach (XmlElement import in doc.SelectNodes("//import")!.Cast<XmlElement>()) {
            string path = import.GetAttribute("path").Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(path)) continue;

            if (path.StartsWith("./")) path = path[2..];
            path = path.Replace("Data/Xml/Trigger/", "trigger/");
            if (!path.StartsWith("trigger/") && !path.Contains('/')) {
                path = $"trigger/{path}";
            }

            PackFileEntry? importFile = xmlReader.Files.FirstOrDefault(f => f.Name.Equals(path, StringComparison.Ordinal))
                ?? xmlReader.Files.FirstOrDefault(f => f.Name.EndsWith('/' + Path.GetFileName(path), StringComparison.OrdinalIgnoreCase));

            if (importFile == null) {
                Console.WriteLine($"Warning: trigger import not found: {path}");
                continue;
            }

            XmlDocument importDoc = xmlReader.GetXmlDocument(importFile);
            foreach (XmlNode stateNode in importDoc.SelectNodes("//state")!.Cast<XmlNode>()) {
                string? stateName = stateNode.Attributes?["name"]?.Value;
                if (!string.IsNullOrEmpty(stateName)) {
                    importedStates[stateName] = stateNode;
                }
            }
        }

        return importedStates;
    }

    private static void MergeImportedStates(XmlDocument doc, Dictionary<string, XmlNode> importedStates) {
        XmlElement? root = doc.DocumentElement;
        if (root == null) return;

        foreach ((string stateName, XmlNode importedState) in importedStates) {
            if (doc.SelectSingleNode($"//state[@name='{stateName}']") == null) {
                root.AppendChild(doc.ImportNode(importedState, true));
            }
        }
    }

    private static void DropDisabledFeatures(XmlDocument doc) {
        foreach (string kind in new[] { "state", "action", "condition" }) {
            List<XmlNode> toRemove = new();
            foreach (XmlNode node in doc.SelectNodes($"//{kind}")!.Cast<XmlNode>()) {
                string? feature = node.Attributes?["feature"]?.Value;
                if (feature != null && !FeatureLocaleFilter.FeatureEnabled(feature)) {
                    toRemove.Add(node);
                }
            }

            foreach (XmlNode node in toRemove) {
                node.ParentNode?.RemoveChild(node);
            }
        }
    }

    private static void NormalizeNames(XmlDocument doc) {
        foreach (XmlElement action in doc.SelectNodes("//action")!.Cast<XmlElement>()) {
            action.SetAttribute("name", Translate(action.GetAttribute("name"), TriggerTranslate.TranslateAction));
        }

        foreach (XmlElement condition in doc.SelectNodes("//condition")!.Cast<XmlElement>()) {
            string name = condition.GetAttribute("name");
            if (name.StartsWith('!')) {
                condition.SetAttribute("negate", "true");
                name = name.TrimStart('!');
            }

            condition.SetAttribute("name", Translate(name, TriggerTranslate.TranslateCondition));
        }
    }

    // multi-word names translate part by part, then collapse to snake_case
    private static string Translate(string name, Func<string, string> translator) {
        var builder = new System.Text.StringBuilder();
        foreach (string split in name.Split('_', ' ')) {
            builder.Append(translator(split));
        }

        return TriggerTranslate.ToSnakeCase(builder.ToString());
    }

    private static EtfMap ProjectScript(XmlDocument doc) {
        var states = new EtfMap();
        var stateNames = new List<object?>();
        foreach (XmlElement state in doc.SelectNodes("//state")!.Cast<XmlElement>()) {
            string stateName = state.GetAttribute("name");
            if (string.IsNullOrEmpty(stateName)) continue;

            stateNames.Add(stateName);

            var stateDoc = new EtfMap();
            stateDoc.Add(A("on_enter"), ProjectActions(state.SelectNodes("onEnter/action")));
            stateDoc.Add(A("on_exit"), ProjectActions(state.SelectNodes("onExit/action")));
            stateDoc.Add(A("conditions"), ProjectConditions(state.SelectNodes("condition")));
            // an onEnter transition skips the condition cycle for one tick
            string enterNext = (state.SelectSingleNode("onEnter/transition") as XmlElement)?.GetAttribute("state") ?? string.Empty;
            stateDoc.Add(A("next_state"), enterNext);
            states.Add(stateName, stateDoc);
        }

        var script = new EtfMap();
        // document order: the first state is the entry state
        script.Add(A("state_names"), stateNames);
        script.Add(A("states"), states);
        return script;
    }

    private static List<object?> ProjectActions(XmlNodeList? nodes) {
        var actions = new List<object?>();
        if (nodes == null) return actions;

        foreach (XmlElement action in nodes.Cast<XmlElement>()) {
            var actionDoc = new EtfMap();
            actionDoc.Add(A("name"), action.GetAttribute("name"));
            actionDoc.Add(A("args"), ArgsDoc(action));
            actions.Add(actionDoc);
        }

        return actions;
    }

    private static List<object?> ProjectConditions(XmlNodeList? nodes) {
        var conditions = new List<object?>();
        if (nodes == null) return conditions;

        foreach (XmlElement condition in nodes.Cast<XmlElement>()) {
            var conditionDoc = new EtfMap();
            conditionDoc.Add(A("name"), condition.GetAttribute("name"));
            conditionDoc.Add(A("negate"), condition.GetAttribute("negate") == "true");
            conditionDoc.Add(A("args"), ArgsDoc(condition));

            string nextState = (condition.SelectSingleNode("transition") as XmlElement)?.GetAttribute("state") ?? string.Empty;
            conditionDoc.Add(A("next_state"), nextState);
            conditionDoc.Add(A("actions"), ProjectActions(condition.SelectNodes("action")));

            conditions.Add(conditionDoc);
        }

        return conditions;
    }

    private static EtfMap ArgsDoc(XmlElement node) {
        var args = new EtfMap();
        foreach (XmlAttribute attr in node.Attributes!.Cast<XmlAttribute>()) {
            if (attr.Name is "name" or "feature" or "negate") continue;
            args.Add(A(TriggerTranslate.ToSnakeCase(attr.Name)), attr.Value);
        }

        return args;
    }
}
