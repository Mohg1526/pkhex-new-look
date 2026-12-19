// Turns Smogon usage stats + Showdown move/item data into one compact JSON keyed by PKHeX IDs.
// Usage: makedata <download dir> <output json>
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PKHeX.Core;

var dl = args[0];
var output = args[1];
var str = GameInfo.GetStrings("en");

static string ToId(string s)
{
    var sb = new StringBuilder();
    foreach (var c in s.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        if (c is >= 'a' and <= 'z' or >= '0' and <= '9') sb.Append(c);
    return sb.ToString();
}

static Dictionary<string, int> Index(string[] names)
{
    var d = new Dictionary<string, int>();
    for (int i = 1; i < names.Length; i++)
    {
        var id = ToId(names[i]);
        if (id.Length != 0) d.TryAdd(id, i);
    }
    return d;
}

var moveIds = Index(str.movelist);
var itemIds = Index(str.itemlist);
var abilityIds = Index(str.abilitylist);
var speciesIds = Index(str.specieslist);
var unresolved = new SortedSet<string>();

(int Species, int Form)? Resolve(string name, EntityContext context)
{
    if (name == "NidoranF") return (29, 0);
    if (name == "NidoranM") return (32, 0);
    if (speciesIds.TryGetValue(ToId(name), out var whole))
        return (whole, 0);
    var parts = name.Split('-');
    for (int i = parts.Length - 1; i >= 1; i--)
    {
        if (!speciesIds.TryGetValue(ToId(string.Join("-", parts[..i])), out var sp))
            continue;
        var formId = ToId(string.Join(" ", parts[i..]));
        if (formId == "f") return (sp, 1); // Indeedee-F, Basculegion-F, Oinkologne-F
        var forms = FormConverter.GetFormList((ushort)sp, str.types, str.forms, context);
        for (int f = 0; f < forms.Length; f++)
        {
            var fid = ToId(forms[f]);
            if (fid.Length != 0 && (fid == formId || fid.StartsWith(formId) || formId.StartsWith(fid)))
                return (sp, f);
        }
        unresolved.Add(name);
        return (sp, 0);
    }
    unresolved.Add(name);
    return null;
}

JsonObject Usage(string folder, EntityContext context)
{
    var acc = new Dictionary<string, (Dictionary<int, double> M, Dictionary<int, double> I, Dictionary<int, double> A, double Total)>();
    foreach (var file in Directory.GetFiles(folder, "*.json"))
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
        foreach (var mon in doc.RootElement.GetProperty("data").EnumerateObject())
        {
            var key = Resolve(mon.Name, context);
            if (key is null) continue;
            var k = $"{key.Value.Species}-{key.Value.Form}";
            if (!acc.TryGetValue(k, out var e))
                acc[k] = e = ([], [], [], 0);
            double total = 0;
            foreach (var a in mon.Value.GetProperty("Abilities").EnumerateObject())
            {
                total += a.Value.GetDouble();
                if (abilityIds.TryGetValue(a.Name, out var id)) e.A[id] = e.A.GetValueOrDefault(id) + a.Value.GetDouble();
            }
            foreach (var m in mon.Value.GetProperty("Moves").EnumerateObject())
                if (moveIds.TryGetValue(m.Name, out var id)) e.M[id] = e.M.GetValueOrDefault(id) + m.Value.GetDouble();
            foreach (var it in mon.Value.GetProperty("Items").EnumerateObject())
                if (itemIds.TryGetValue(it.Name, out var id)) e.I[id] = e.I.GetValueOrDefault(id) + it.Value.GetDouble();
            acc[k] = (e.M, e.I, e.A, e.Total + total);
        }
    }

    JsonArray Top(Dictionary<int, double> d, double total, int max)
    {
        var arr = new JsonArray();
        foreach (var (id, w) in d.OrderByDescending(p => p.Value).Take(max))
        {
            var pct = Math.Round(w / total * 100, 1);
            if (pct < 1) break;
            arr.Add(new JsonArray(id, Math.Min(100, pct)));
        }
        return arr;
    }

    var result = new JsonObject();
    foreach (var (k, e) in acc.OrderBy(p => p.Key))
    {
        if (e.Total <= 0) continue;
        result[k] = new JsonObject { ["m"] = Top(e.M, e.Total, 20), ["i"] = Top(e.I, e.Total, 10), ["a"] = Top(e.A, e.Total, 4) };
    }
    return result;
}

// Short descriptions from Showdown's text files: the top-level shortDesc of each entry (not the per-generation overrides).
Dictionary<string, string> Descriptions(string path)
{
    var d = new Dictionary<string, string>();
    string? name = null;
    string? desc = null, shortDesc = null;
    foreach (var line in File.ReadLines(path))
    {
        var m = Regex.Match(line, "^\\t\"?[a-z0-9]+\"?: \\{");
        if (m.Success) { name = null; desc = shortDesc = null; continue; }
        if (line.StartsWith("\t\tname: ")) name = JsonSerializer.Deserialize<string>(line[8..].TrimEnd(','));
        else if (line.StartsWith("\t\tshortDesc: ")) shortDesc = JsonSerializer.Deserialize<string>(line[13..].TrimEnd(','));
        else if (line.StartsWith("\t\tdesc: ")) desc = JsonSerializer.Deserialize<string>(line[8..].TrimEnd(','));
        if (name is not null && (shortDesc ?? desc) is { } text)
            d[ToId(name)] = text;
    }
    return d;
}

var moveText = Descriptions(Path.Combine(dl, "ps", "text_moves.ts"));
var itemText = Descriptions(Path.Combine(dl, "ps", "text_items.ts"));
var abilityText = Descriptions(Path.Combine(dl, "ps", "text_abilities.ts"));

var moves = new JsonObject();
using (var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dl, "ps", "moves.json"))))
{
    foreach (var mv in doc.RootElement.EnumerateObject())
    {
        var v = mv.Value;
        if (!v.TryGetProperty("name", out var n)) continue;
        var nid = ToId(n.GetString()!);
        if (!moveIds.TryGetValue(nid, out var id) || moves.ContainsKey(id.ToString())) continue;
        int cat = v.GetProperty("category").GetString() switch { "Physical" => 0, "Special" => 1, _ => 2 };
        int power = v.TryGetProperty("basePower", out var bp) ? bp.GetInt32() : 0;
        int accuracy = v.TryGetProperty("accuracy", out var ac) && ac.ValueKind == JsonValueKind.Number ? ac.GetInt32() : -1;
        int priority = v.TryGetProperty("priority", out var pr) ? pr.GetInt32() : 0;
        int contact = v.TryGetProperty("flags", out var fl) && fl.TryGetProperty("contact", out _) ? 1 : 0;
        moves[id.ToString()] = new JsonArray(cat, power, accuracy, priority, contact, moveText.GetValueOrDefault(nid, ""));
    }
}

var items = new JsonObject();
foreach (var (nid, text) in itemText)
    if (itemIds.TryGetValue(nid, out var id)) items[id.ToString()] = text;

var abilities = new JsonObject();
foreach (var (nid, text) in abilityText)
    if (abilityIds.TryGetValue(nid, out var id)) abilities[id.ToString()] = text;

var root = new JsonObject
{
    ["about"] = "Usage: Smogon (smogon.com/stats). Move, item and ability data: Pokémon Showdown (MIT licence).",
    ["usageSource"] = new JsonObject { ["9"] = "Smogon battle stats, November 2026", ["8"] = "Smogon battle stats, October 2022" },
    ["moves"] = moves,
    ["items"] = items,
    ["abilities"] = abilities,
    ["usage"] = new JsonObject
    {
        ["9"] = Usage(Path.Combine(dl, "gen9"), EntityContext.Gen9),
        ["8"] = Usage(Path.Combine(dl, "gen8"), EntityContext.Gen8),
    },
};
File.WriteAllText(output, root.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
Console.WriteLine($"moves {moves.Count} (with text {moves.Count(m => ((JsonArray)m.Value!)[5]!.GetValue<string>().Length > 0)}), items {items.Count}, abilities {abilities.Count}, usage9 {root["usage"]!["9"]!.AsObject().Count}, usage8 {root["usage"]!["8"]!.AsObject().Count}, size {new FileInfo(output).Length / 1024} KB");
Console.WriteLine("unresolved forms (merged into the base form or skipped): " + string.Join(", ", unresolved.Take(60)) + (unresolved.Count > 60 ? $" ...+{unresolved.Count - 60}" : ""));
var g = root["usage"]!["9"]!["445-0"];
Console.WriteLine("Garchomp gen9: " + g?.ToJsonString());
