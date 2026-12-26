using System.Diagnostics;
using Game.Economy;
var clock = Stopwatch.StartNew();
var a = Assumptions.Shipped;
if (args.Length > 1) a = a.Smaller(int.Parse(args[1]), 90);
var o = Simulation.Run(Path.GetFullPath(args[0]), a);
Console.WriteLine($"{clock.Elapsed.TotalSeconds:0.0} s");
foreach (var t in a.Types)
{
    var l = o.Of(t.Id).ToList();
    Console.WriteLine("== " + t.Id);
    foreach (var d in Simulation.ShownDays) Console.WriteLine(l.Select(x => x.Days[d]).OrderBy(x => x.Rank).ToList()[l.Count / 2]);
    foreach (var k in l.SelectMany(x => x.FirstDay.Keys).Distinct().Where(k=>!k.StartsWith("level")).Order()) { var ds = l.Where(x => x.FirstDay.ContainsKey(k)).Select(x => x.FirstDay[k]).Order().ToList(); Console.Write($"{k}: {ds.Count}x d{ds[ds.Count / 2]} | "); }
    Console.WriteLine();
    for (var m = 0; m < 3; m++) Console.WriteLine($"m{m + 1} free crystals {l.Select(x => x.FreeCrystals(m)).Order().ToList()[l.Count / 2]}: " + string.Join(", ", l.SelectMany(x => x.Purse.Sources("crystals", m)).GroupBy(s => s.From).Select(g => $"{g.Key} {(double)g.Sum(s => s.Count) / l.Count:0.0}")));
    foreach (var g in o.Rules.Goods) Console.WriteLine($"  {g.Id}: " + string.Join(" | ", Enumerable.Range(0, 3).Select(m => $"+{l.Average(x => x.Purse.Came(g.Id, m)):0} -{l.Average(x => x.Purse.Went(g.Id, m)):0}")) + $" = {l.Average(x => x.Purse.Held(g.Id)):0}");
}
