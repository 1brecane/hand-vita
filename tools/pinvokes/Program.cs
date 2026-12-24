// Lists native plugin imports (P/Invoke) per assembly and library. usage: pinvokes <Managed dir> <game-pack.json>
using System.Text.Json;
using Mono.Cecil;
IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts) { foreach (var t in ts) { yield return t; foreach (var n in All(t.NestedTypes)) yield return n; } }
var pack = JsonDocument.Parse(File.ReadAllText(args[1]));
foreach (var a in pack.RootElement.GetProperty("assemblies").EnumerateArray())
{
    var name = a.GetProperty("name").GetString();
    var m = ModuleDefinition.ReadModule(Path.Combine(args[0], name + ".dll"));
    var p = All(m.Types).SelectMany(t => t.Methods).Where(x => x.IsPInvokeImpl && x.PInvokeInfo != null).ToList();
    foreach (var g in p.GroupBy(x => x.PInvokeInfo.Module.Name))
        Console.WriteLine($"{name,-36} {g.Key,-28} {g.Count(),5}  {string.Join(", ", g.Select(x => x.DeclaringType.Name).Distinct().Take(6))}");
}
if (args.Length > 2)
    File.WriteAllLines(args[2], pack.RootElement.GetProperty("assemblies").EnumerateArray().SelectMany(a => { var n = a.GetProperty("name").GetString();
        return All(ModuleDefinition.ReadModule(Path.Combine(args[0], n + ".dll")).Types).SelectMany(t => t.Methods.Where(m => m.HasBody).Select(m => n + "\t" + t.FullName + "\t" + m.Name)); }).Distinct());
