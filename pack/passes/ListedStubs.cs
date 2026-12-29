using System;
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
        return n + CoachTries(module, log) + MouseWhenPresent(module, log);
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

    static void LongBranches(MethodDefinition m)
    {
        var all = typeof(Mono.Cecil.Cil.OpCodes).GetFields().Select(f => (Mono.Cecil.Cil.OpCode)f.GetValue(null)).ToList();
        foreach (var i in m.Body.Instructions.Where(i => i.OpCode.OperandType == Mono.Cecil.Cil.OperandType.ShortInlineBrTarget))
            i.OpCode = all.First(o => o.OperandType == Mono.Cecil.Cil.OperandType.InlineBrTarget && o.Name + ".s" == i.OpCode.Name);
    }

    // Puts `code` before `at`, where the branches to `at` made before now lead to it.
    static void InsertAt(MethodDefinition m, Mono.Cecil.Cil.Instruction at, Mono.Cecil.Cil.Instruction[] code)
    {
        foreach (var i in m.Body.Instructions)
            if (i.Operand == (object)at) i.Operand = code[0];
        var il = m.Body.GetILProcessor();
        foreach (var i in code) il.InsertBefore(at, i);
    }

    // The menus look for what is under the mouse every frame, through every panel, whether there is a mouse or not:
    // only when Input.mousePresent, false on the Vita (its touch screen goes through ProcessTouchEvents).
    static int MouseWhenPresent(ModuleDefinition module, List<string> log)
    {
        MethodDefinition m = AssemblyRefs.AllTypes(module.Types).Where(t => t.FullName == "Rewired.Integration.UnityUI.RewiredStandaloneInputModule")
            .SelectMany(t => t.Methods).FirstOrDefault(x => x.HasBody && x.Name == "get_isMouseSupported");
        if (m == null) return 0;
        // Some method of the module calls UnityEngine.Input: its reference names the right assembly.
        var input = AssemblyRefs.AllTypes(module.Types).SelectMany(t => t.Methods).Where(x => x.HasBody).SelectMany(x => x.Body.Instructions)
            .Select(i => i.Operand as MethodReference).First(r => r != null && r.DeclaringType.FullName == "UnityEngine.Input").DeclaringType;
        var present = new MethodReference("get_mousePresent", module.TypeSystem.Boolean, input);
        var il = m.Body.GetILProcessor();
        var first = m.Body.Instructions[0];
        il.InsertBefore(first, il.Create(Mono.Cecil.Cil.OpCodes.Call, present));
        il.InsertBefore(first, il.Create(Mono.Cecil.Cil.OpCodes.Brtrue, first));
        il.InsertBefore(first, il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0));
        il.InsertBefore(first, il.Create(Mono.Cecil.Cil.OpCodes.Ret));
        log.Add("MOUSE only when present in " + m.FullName);
        return 1;
    }
}
