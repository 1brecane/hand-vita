// Queries the game's IL. usage: ilq <Managed dir> refs <assembly name> | callers <Type::Method substring> | subs <type full name> | il <Type::Method>
using Mono.Cecil;
using Mono.Cecil.Cil;
IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts) { foreach (var t in ts) { yield return t; foreach (var n in All(t.NestedTypes)) yield return n; } }
var res = new DefaultAssemblyResolver(); res.AddSearchDirectory(args[0]);
var mods = Directory.GetFiles(args[0], "*.dll").Where(f => !Path.GetFileName(f).StartsWith("System") && !Path.GetFileName(f).StartsWith("mscorlib"))
    .Select(f => { try { return ModuleDefinition.ReadModule(f, new ReaderParameters { AssemblyResolver = res }); } catch { return null; } }).Where(m => m != null).ToList();
var q = args[2];
switch (args[1])
{
    case "refs":
        foreach (var m in mods.Where(m => m.AssemblyReferences.Any(r => r.Name == q))) Console.WriteLine(m.Name); break;
    case "callers":
        foreach (var m in mods) foreach (var t in All(m.Types)) foreach (var x in t.Methods.Where(x => x.HasBody))
            if (x.Body.Instructions.Any(i => i.Operand is MemberReference r && (r.DeclaringType?.FullName + "::" + r.Name).Contains(q))) Console.WriteLine($"{m.Name}\t{t.FullName}::{x.Name}"); break;
    case "subs":
        bool Is(TypeDefinition t) { for (int k = 0; k < 20 && t?.BaseType != null; k++) { if (t.BaseType.GetElementType().FullName == q) return true; try { t = t.BaseType.Resolve(); } catch { return false; } } return false; }
        foreach (var m in mods) foreach (var t in All(m.Types).Where(Is)) Console.WriteLine($"{m.Name}\t{t.FullName}"); break;
    case "types":
        foreach (var t in All(mods.First(m => m.Name == q + ".dll").Types)) { Console.WriteLine($"{(t.IsPublic || t.IsNestedPublic ? "public " : "")}{(t.IsInterface ? "interface" : t.IsAbstract ? "abstract" : t.IsEnum ? "enum" : "class")} {t.FullName} : {t.BaseType?.FullName} {string.Join(", ", t.Interfaces.Select(i => i.InterfaceType.FullName))}");
            foreach (var f in t.Fields) Console.WriteLine("    F " + f.FullName + (f.HasConstant ? " = " + f.Constant : "")); foreach (var x in t.Methods) Console.WriteLine("    M " + (x.IsPublic ? "public " : "") + (x.IsAbstract ? "abstract " : x.IsVirtual ? "virtual " : "") + x.FullName); } break;
    case "str":
        foreach (var m in mods) foreach (var t in All(m.Types)) foreach (var x in t.Methods.Where(x => x.HasBody))
            if (x.Body.Instructions.Any(i => i.Operand is string r && r.Contains(q))) Console.WriteLine($"{m.Name}\t{t.FullName}::{x.Name}"); break;
    case "asmattr":
        foreach (var m in mods.Where(m => m.Assembly != null)) foreach (var a in m.Assembly.CustomAttributes.Where(a => a.AttributeType.Name == q)) Console.WriteLine($"{m.Name}\t{string.Join(" | ", a.ConstructorArguments.Select(c => c.Value))}"); break;
    case "attr":
        foreach (var m in mods) foreach (var t in All(m.Types)) { if (t.CustomAttributes.Any(a => a.AttributeType.Name == q)) Console.WriteLine($"{m.Name}\t{t.FullName}");
            foreach (var x in t.Methods.Where(x => x.CustomAttributes.Any(a => a.AttributeType.Name == q))) Console.WriteLine($"{m.Name}\t{t.FullName}::{x.Name}"); } break;
    case "saved": // system types BinaryFormatter meets from these types (comma separated), subclasses included, with the field that holds them
    {
        var all = mods.SelectMany(m => All(m.Types)).ToList(); var kids = new Dictionary<string, List<TypeDefinition>>();
        foreach (var t in all.Where(t => t.BaseType != null)) { var b = t.BaseType.GetElementType().FullName; if (!kids.TryGetValue(b, out var l)) kids[b] = l = new(); l.Add(t); }
        var seen = new HashSet<string>(); var todo = new Queue<(TypeReference, string)>(); var found = new SortedDictionary<string, string>();
        foreach (var n in q.Split(',')) todo.Enqueue((all.First(t => t.FullName == n), "root"));
        while (todo.Count > 0) { var (t, via) = todo.Dequeue();
            while (t is TypeSpecification sp && t is not GenericInstanceType) t = sp.ElementType;
            if (t is GenericParameter || !seen.Add(t.FullName)) continue;
            if (t is GenericInstanceType g) foreach (var a in g.GenericArguments) todo.Enqueue((a, via));
            TypeDefinition d = null; try { d = t.Resolve(); } catch { }
            if (d == null || d.Module.Name.StartsWith("mscorlib") || d.Module.Name.StartsWith("System")) { found.TryAdd(t.FullName, via); continue; }
            if (kids.TryGetValue(d.FullName, out var ks)) foreach (var k in ks) todo.Enqueue((k, "subclass of " + d.Name));
            if (!d.IsSerializable && !d.IsInterface) { found.TryAdd("NOT SERIALIZABLE " + t.FullName, via); continue; }
            if (d.BaseType != null) todo.Enqueue((d.BaseType, via));
            foreach (var f in d.Fields.Where(f => !f.IsStatic && !f.IsNotSerialized)) todo.Enqueue((f.FieldType, d.FullName + "." + f.Name)); }
        foreach (var kv in found) Console.WriteLine($"{kv.Key}\t{kv.Value}"); break;
    }
    case "il":
        foreach (var m in mods) foreach (var t in All(m.Types)) foreach (var x in t.Methods.Where(x => t.FullName + "::" + x.Name == q))
        { Console.WriteLine("== " + x.FullName); if (x.HasBody) { foreach (var i in x.Body.Instructions) Console.WriteLine("  " + i); } if (x.HasBody) foreach (var h in x.Body.ExceptionHandlers) Console.WriteLine($"  EH {h.HandlerType} {h.CatchType} try {h.TryStart?.Offset:x4}-{h.TryEnd?.Offset:x4} -> {h.HandlerStart?.Offset:x4}"); } break;
}
