// Lists the Unity engine icalls reachable from the game's own assemblies.
// usage: icallscan <Managed dir> <out dir> [assembly names to skip as roots, comma separated]
using Mono.Cecil;
using Mono.Cecil.Cil;

var dir = args[0]; var outDir = args[1];
var skip = new HashSet<string>(args.Length > 2 ? args[2].Split(',') : Array.Empty<string>());
Directory.CreateDirectory(outDir);
var resolver = new DefaultAssemblyResolver(); resolver.AddSearchDirectory(dir);
bool Framework(string n) => n == "mscorlib" || n == "netstandard" || n == "System" || n.StartsWith("System.") || n.StartsWith("Mono.") || n.StartsWith("Microsoft.");
bool Engine(string n) => n == "UnityEngine" || n.StartsWith("UnityEngine.") && n != "UnityEngine.UI";

var roots = new List<AssemblyDefinition>();
foreach (var f in Directory.GetFiles(dir, "*.dll"))
{
    AssemblyDefinition a;
    try { a = AssemblyDefinition.ReadAssembly(f, new ReaderParameters { AssemblyResolver = resolver }); } catch { continue; }
    if (!Framework(a.Name.Name) && !Engine(a.Name.Name) && !skip.Contains(a.Name.Name)) roots.Add(a);
}
IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts) { foreach (var t in ts) { yield return t; foreach (var n in All(t.NestedTypes)) yield return n; } }

var from = new Dictionary<MethodDefinition, HashSet<string>>();
var work = new Queue<(MethodDefinition m, string root)>();
void Visit(MethodDefinition m, string root)
{
    if (!from.TryGetValue(m, out var s)) from[m] = s = new HashSet<string>();
    if (s.Add(root)) work.Enqueue((m, root));
}
foreach (var a in roots) foreach (var t in All(a.MainModule.Types)) foreach (var m in t.Methods) Visit(m, a.Name.Name);
int methods = from.Count, unresolved = 0;
var cache = new Dictionary<string, MethodDefinition>();
while (work.Count > 0)
{
    var (m, root) = work.Dequeue();
    if (!m.HasBody) continue;
    foreach (var i in m.Body.Instructions)
    {
        if (i.Operand is not MethodReference r) continue;
        var scope = r.DeclaringType.GetElementType().Scope?.Name?.Replace(".dll", "") ?? "";
        if (Framework(scope)) continue;
        if (!cache.TryGetValue(r.FullName, out var d)) { try { d = r.Resolve(); } catch { d = null; } cache[r.FullName] = d; if (d == null && r.DeclaringType is not ArrayType) unresolved++; }
        if (d == null) continue;
        var an = d.Module.Assembly.Name.Name;
        if (Engine(an)) Visit(d, root);
    }
}
// IL2CPP's icall name: full type name with '/' for nested types, then the parameter types.
string Sig(MethodDefinition m) => m.DeclaringType.FullName + "::" + m.Name + "(" + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName)) + ")";
var ic = from.Where(k => k.Key.IsInternalCall && Engine(k.Key.Module.Assembly.Name.Name)).ToList();
File.WriteAllLines(Path.Combine(outDir, "icalls.txt"), ic.Select(k => Sig(k.Key)).Distinct().OrderBy(x => x, StringComparer.Ordinal));
File.WriteAllLines(Path.Combine(outDir, "icalls-by-user.tsv"), ic.Select(k => Sig(k.Key) + "\t" + k.Key.Module.Assembly.Name.Name + "\t" + string.Join(",", k.Value.OrderBy(x => x))).OrderBy(x => x, StringComparer.Ordinal));
Console.WriteLine($"roots={roots.Count} methods={methods} reachable={from.Count} unresolved={unresolved} icalls={ic.Count}");
foreach (var g in ic.GroupBy(k => k.Key.Module.Assembly.Name.Name).OrderByDescending(g => g.Count())) Console.WriteLine($"{g.Count(),5} {g.Key}");
