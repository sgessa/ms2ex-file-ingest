using Maple2.File.Ingest.Etf;
using Maple2.File.IO;
using Maple2.File.Parser;
using Maple2.File.Parser.Xml.Table;
using System.Text.RegularExpressions;
using static Maple2.File.Ingest.Projection.Doc;

namespace Maple2.File.Ingest.Mapper;

/// <summary>
/// Projects the server constants table (Server.m2d table/Server/constants.xml)
/// into one flat ETF document keyed by snake_case constant names.
/// </summary>
public sealed partial class ServerConstantsMapper {
    private readonly ServerTableParser parser;

    public ServerConstantsMapper(M2dReader xmlReader) {
        parser = new ServerTableParser(xmlReader);
    }

    public EtfMap Constants() {
        var constants = new EtfMap();

        foreach ((string key, Constants.Key constant) in parser.ParseConstants()) {
            constants.Add(A(Snake(key.Trim())), Value(constant.value));
        }

        return constants;
    }

    // acronym-aware snake_case (RecoveryHPWaitTick -> recovery_hp_wait_tick);
    // Doc.ToSnake splits acronym runs, which would change existing keys
    private static readonly Regex WordBoundary = new("([a-z0-9])([A-Z])", RegexOptions.Compiled);

    private static readonly Regex AcronymBoundary = new("([A-Za-z0-9])([A-Z][a-z])", RegexOptions.Compiled);

    private static string Snake(string name) =>
        AcronymBoundary.Replace(WordBoundary.Replace(name, "$1_$2"), "$1_$2")
        .ToLowerInvariant();

    // constants are untyped strings ("1000", "2.0f", "true"); normalise to
    // long/double/bool so ms2ex reads plain terms
    private static object Value(string raw) {
        string value = raw.Trim();

        if (long.TryParse(value, out long intValue)) {
            return intValue;
        }

        if (double.TryParse(value.TrimEnd('f', 'F'), out double doubleValue)) {
            return doubleValue;
        }

        return value switch {
            "true" => true,
            "false" => false,
            _ => value
        };
    }
}
