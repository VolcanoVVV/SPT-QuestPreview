using System.Text.Json;
using ObjectsPreview;
using ObjectsPreview.UI;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static void VerifyLayout(TooltipContent doc, int width, string id)
{
    var rows = doc.Parts.Select(p => new Row(p)).ToList();
    float height = TooltipFlow.Arrange(rows, width);
    var visible = rows.Where(r => r.Visible).ToArray();
    Check(visible.Length != 0 && height >= 34, id + " empty");
    for (int i = 0; i < visible.Length; i++)
    {
        var slot = visible[i].Slot;
        Check(slot.Left >= 0 && slot.Width > 0 && slot.Left + slot.Width <= width &&
              slot.Height >= 34 && slot.Top >= 0 && slot.Top + slot.Height <= height, id + " overflow");
        for (int j = 0; j < i; j++)
        {
            var other = visible[j].Slot;
            Check(other.Top+other.Height <= slot.Top || other.Left+other.Width <= slot.Left, id + " overlap");
        }
    }
    foreach (int cols in new[]{2,3,4})
    {
        var pages = TooltipGroupPage.Paginate(doc.Groups, cols);
        var ids = pages.SelectMany(p => p.Group.Ids.Skip(p.Start).Take(p.Count));
        Check(ids.SequenceEqual(doc.Groups.SelectMany(g => g.Ids)), id + " missing item");
        Check(pages.All(p => p.Count > 0 && p.Count <= cols), id + " invalid page");
    }
}

static void Fixtures()
{
    int revision = 0, reads = 0;
    string stock = "1/4";
    var doc = new TooltipContent("Synthetic")
        .Add(20, TooltipGlyph.Link, "FutureMod")
        .Add(20, TooltipGlyph.Armor, "Equipment", true)
        .Add(20, TooltipGlyph.Armor, "Equipment", true)
        .Bind(10, TooltipGlyph.Box, () => { reads++; return stock; }, () => revision, true)
        .Add(0, TooltipGlyph.Warning, UiText.Forbidden + string.Format(UiText.GroupCount, 2));
    var travel = new TooltipContent("EXFIL_Train").Add(10, TooltipGlyph.Exit, UiText.Survived + " / " + UiText.RunThrough);
    travel.EquipmentGroups(UiText.Gear, [["a"], ["b"], ["c"], ["d"]], false);
    Check(travel.Groups.Count == 1 && travel.Groups[0].Ids.Count == 4 &&
        travel.Groups[0].Label.Contains(UiText.Chinese ? "任选" : "Any one") && travel.Parts[0].Glyph == TooltipGlyph.Exit, "extraction alternatives");
    travel.EquipmentGroups(UiText.Gear, [["e", "f"], ["g"]], true);
    Check(travel.Groups.Count == 3 && travel.Groups[1].Ids.Count == 2 && travel.Groups[2].Forbidden &&
        travel.Parts[0].Glyph == TooltipGlyph.Warning, "forbidden combinations retained");
    Check(!travel.FoundInRaid && travel.Add(12, TooltipGlyph.Fir, UiText.Fir).FoundInRaid, "FIR flag");
    VerifyLayout(travel, 208, "extraction with equipment");
    var bound = doc.Parts[1];
    Check(!bound.Refresh() && reads == 1, "unchanged binding polled");
    revision++;
    Check(!bound.Refresh() && reads == 2, "unchanged value invalidated");
    stock = "4/4"; revision++;
    Check(bound.Refresh() && bound.Text == stock && reads == 3, "stale inventory");
    Check(doc.Parts.Count == 5 && doc.Parts[0].Glyph == TooltipGlyph.Warning, "priority or multiplicity");
    doc.Group("必须", new[]{"1","2","3","4","5"});
    doc.Group("禁止", new[]{"6","7"}, true);
    var p = TooltipGroupPage.Paginate(doc.Groups, 4);
    Check(p.Count == 3 && p[1].Count == 1 && p[2].Group.Forbidden, "must and ban mixed");
    VerifyLayout(doc, 210, "mixed");
    var pair = doc.Parts.Skip(3).Select(x => new Row(x)).ToList();
    Check(TooltipFlow.Arrange(pair, 480) == 34 && TooltipFlow.Arrange(pair, 190) == 74, "pair and wrap");
    stock = ""; revision++;
    Check(bound.Refresh(), "empty binding");
    VerifyLayout(doc, 360, "removed");
    stock = new string('装', 400); revision++;
    Check(bound.Refresh(), "long binding");
    VerifyLayout(doc, 260, "long");
    for (int mask = 0; mask < 16; mask++)
    {
        var strips = new TooltipStrips();
        var offsets = new List<float>();
        var sizes = new List<int>();
        for (int bit = 0; bit < 4; bit++)
        {
            bool active = (mask & (1<<bit)) != 0;
            if (active) sizes.Add(100+bit);
            strips.Register(active, 100+bit, offsets.Add);
        }
        strips.Mount();
        Check(offsets.Count == sizes.Count && strips.Height == sizes.Sum(), "strip visibility");
        for (int i = 0; i < sizes.Count; i++)
            Check(offsets[i] == sizes.Skip(i+1).Sum(), "strip overlap");
    }
}

static IEnumerable<JsonElement> Children(JsonElement node)
{
    if (node.TryGetProperty("counter", out var c) && c.ValueKind == JsonValueKind.Object &&
        c.TryGetProperty("conditions", out var kids) && kids.ValueKind == JsonValueKind.Array)
        foreach (var k in kids.EnumerateArray()) yield return k;
}

// Project actual database shapes to measured rows. No Unity native calls or live profile are needed.
static void Project(JsonElement node, TooltipContent doc)
{
    string type = node.GetProperty("conditionType").GetString()!;
    var glyph = type switch
    {
        "Equipment" => TooltipGlyph.Armor,
        "Kills" or "Shots" => TooltipGlyph.Target,
        "Time" => TooltipGlyph.Clock,
        "InZone" or "VisitPlace" or "Location" => TooltipGlyph.Map,
        "ExitStatus" or "ExitName" => TooltipGlyph.Exit,
        "HealthEffect" => TooltipGlyph.Health,
        "WeaponAssembly" => TooltipGlyph.Tool,
        _ => TooltipGlyph.Link
    };
    string target = node.TryGetProperty("target", out var t) ? t.ToString() : "";
    doc.Add(20, glyph, type + " " + target, true);
    if (node.TryGetProperty("onlyFoundInRaid", out var fir) && fir.ValueKind == JsonValueKind.True)
        doc.Add(12, TooltipGlyph.Fir, UiText.Fir, true);
    foreach (var prop in node.EnumerateObject())
    {
        if (prop.Value.ValueKind != JsonValueKind.Array ||
            prop.Name is not ("equipmentInclusive" or "equipmentExclusive" or "weaponModsInclusive" or
                "weaponModsExclusive" or "containsItems" or "weapon" or "savageRole")) continue;
        if (prop.Name is "equipmentInclusive" or "equipmentExclusive")
        {
            var groups = prop.Value.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Array)
                .Select(g => g.EnumerateArray().Select(id => id.ToString()).ToArray()).ToArray();
            doc.EquipmentGroups(UiText.Gear, groups, prop.Name == "equipmentExclusive");
            continue;
        }
        var flat = new List<string>();
        foreach (var item in prop.Value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Array)
                doc.Group(prop.Name, item.EnumerateArray().Select(v => v.ToString()), prop.Name.EndsWith("Exclusive"));
            else flat.Add(item.ToString());
        }
        doc.Group(prop.Name, flat);
    }
    foreach (var child in Children(node)) Project(child, doc);
}

using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
foreach (var zh in new[] { true, false })
{
    UiText.Chinese = zh;
    Fixtures();
    int quests = 0, objectives = 0, groups = 0, cases = 0;
    var shapes = new HashSet<string>();
    foreach (var quest in data.RootElement.EnumerateObject())
    {
        quests++;
        var conditions = quest.Value.GetProperty("conditions");
        foreach (var scope in new[]{"AvailableForFinish", "Fail"})
        {
            if (!conditions.TryGetProperty(scope, out var list) || list.ValueKind != JsonValueKind.Array) continue;
            foreach (var node in list.EnumerateArray())
            {
                var children = Children(node).Select(n => n.GetProperty("conditionType").GetString()).Order().ToArray();
                if (children.Length != 0) shapes.Add(string.Join(" + ", children));
                if (scope == "Fail") continue;
                objectives++;
                var doc = new TooltipContent(quest.Name);
                if (conditions.TryGetProperty("Fail", out var fail) && fail.ValueKind == JsonValueKind.Array && fail.GetArrayLength() > 0)
                    doc.Add(0, TooltipGlyph.Warning, UiText.Failed + " × " + fail.GetArrayLength());
                Project(node, doc);
                groups += doc.Groups.Count;
                foreach (bool expanded in new[]{false,true})
                {
                    if (expanded) doc.Add(90, TooltipGlyph.Notes, (UiText.Chinese ? "任务原文 · " : "Quest text · ") + quest.Name);
                    foreach (int width in new[]{208, 326, 480, 764})
                    {
                        VerifyLayout(doc, width, quest.Name);
                        cases++;
                    }
                }
            }
        }
    }
    if (args.Length == 3 && args[1] == "--addon")
        Check(quests == int.Parse(args[2]) && objectives >= quests && cases == objectives * 8, "incomplete addon fixture set");
    else Check(quests >= 866 && objectives >= 2530 && shapes.Count >= 28 && groups > 0, "incomplete 5.0 fixture set");
    Console.WriteLine($"PASS ({(zh ? "zh" : "en")}): {quests} quests, {objectives} objectives, {shapes.Count} counter shapes, {groups} media groups, {cases} simulated layouts.");
}

sealed class Row(TooltipPart part) : ITooltipRow
{
    public TooltipSlot Slot;
    public bool Visible => part.Text.Length > 0;
    public bool Compact => part.Compact;
    public float PreferredWidth => 44 + part.Text.Sum(c => c < 128 ? 9 : 17);
    public float Measure(float width) => 34 + 22 * Math.Max(0, MathF.Ceiling((PreferredWidth - 44) / (width-44)) - 1);
    public void Place(TooltipSlot slot) => Slot = slot;
}
