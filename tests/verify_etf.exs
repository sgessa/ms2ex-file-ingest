# Verifies C#-encoded ETF blobs decode (safely) to the expected terms.
out_dir = Path.join(__DIR__, "bin/Debug/net8.0/Fixtures/out")



simple_map =
  {:ok,
   %{
     "name" => "sword",
     "level" => 42,
     "rate" => 1.5,
     "enabled" => true,
     "disabled" => false,
     "nothing" => nil,
     "tags" => ["a", "b"],
     "nested" => %{1 => :none, 300 => -5},
     "big_id" => 4_294_967_296,
     "huge_id" => 9_007_199_254_740_993
   }}

empty_containers = {:empty_list, [], :empty_map, %{}}

large_map = {:m, Map.new(0..299, fn i -> {i, i * 2} end)}

metadata_like = %{
  "id" => 20_000_001,
  "name" => "Test Item",
  "slot_names" => [1, 5],
  "dismantable?" => true,
  "limit" => %{"level" => 25, "job_limits" => [0], "job_recommends" => [0], "transfer_type" => 2},
  "option" => %{
    "constant_id" => 1001,
    "pick_id" => nil,
    "static_id" => nil,
    "random_id" => nil,
    "level_factor" => 0.5
  },
  "content" => [
    %{
      "drop_group" => 1,
      "smart_drop_rate" => 30,
      "id" => 15_000_001,
      "id2" => 0,
      "min_amount" => 1,
      "max_amount" => 3,
      "rarity" => 2,
      "enchant_level" => 0
    }
  ],
  "pick_options" => [{:health, 120}]
}

expected = %{
  "simple_map" => simple_map,
  "empty_containers" => empty_containers,
  "large_map" => large_map,
  "metadata_like" => metadata_like
}

Enum.each(expected, fn {name, want} ->
  for suffix <- ["", "_compressed"] do
    path = Path.join(out_dir, "#{name}#{suffix}.bin")
    data = File.read!(path)
    got = :erlang.binary_to_term(data, [:safe])

    if got == want do
      IO.puts("PASS #{Path.basename(path)}")
    else
      IO.puts("FAIL #{Path.basename(path)}")
      IO.inspect(got, label: "got", limit: :infinity)
      System.stop(1)
    end
  end
end)

IO.puts("All ETF samples verified.")
System.halt(0)
