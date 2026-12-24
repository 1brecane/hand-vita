using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

// Stubs the methods pack/stubs.txt names (make_pack.py writes StubList.cs from it): code dn2cpp can't translate yet.
// Every entry is a gap to review, not a fix.
static class ListedStubs
{
    public static int Run(ModuleDefinition module, List<string> log, List<string> errors)
    {
        int n = 0;
        string assembly = module.Assembly.Name.Name;
        foreach (string[] entry in StubList.Entries.Where(e => e[0] == assembly))
        {
            var found = AssemblyRefs.AllTypes(module.Types).SelectMany(t => t.Methods)
                .Where(m => m.HasBody && m.DeclaringType.FullName == entry[1] && m.Name == entry[2]).ToArray();
            if (found.Length == 0) errors.Add("LISTED " + entry[1] + "::" + entry[2] + ": NO MATCH");
            foreach (MethodDefinition m in found)
            {
                string why = PlatformStubs.Stub(m);
                if (why != null) { errors.Add("LISTED " + m.FullName + ": " + why); continue; }
                log.Add("LISTED stub " + m.FullName);
                n++;
            }
        }
        return n + CoachTries(module, log);
    }

    // The tutorial's coach draws a line at random until it finds one he hasn't said, up to 500 times in one frame. Once
    // he has said them all that is two thirds of a second on the Vita, over and over: 12 draws find a new line nearly
    // as surely, and he repeats one otherwise, as he does after 500.
    static int CoachTries(ModuleDefinition module, List<string> log)
    {
        int n = 0;
        foreach (MethodDefinition m in AssemblyRefs.AllTypes(module.Types).SelectMany(t => t.Methods)
            .Where(m => m.HasBody && m.Name == "PickDialog" && m.DeclaringType.FullName == "ProofOfConceptDialogBehaviorData/ExerciceDialog"))
            foreach (var i in m.Body.Instructions.Where(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4 && (int)i.Operand == 500))
            {
                i.Operand = 12;
                log.Add("COACH tries 12 in " + m.FullName);
                n++;
            }
        return n;
    }
}
