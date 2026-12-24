using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Addressables' catalog reader. Of the kinds of key it decodes, only a System.Type key needs a type looked up by GUID,
// which AOT code can't do: that one reads as null, the others (strings, numbers, hashes, JSON objects) are untouched.
static class AddressablesAot
{
    public static int Run(ModuleDefinition module, List<string> log, List<string> errors)
    {
        int n = 0;
        TypeDefinition type = module.GetType("UnityEngine.AddressableAssets.Utility.SerializationUtilities");
        if (type == null) { errors.Add("ADDRESSABLES no SerializationUtilities"); return 0; }
        foreach (MethodDefinition m in type.Methods.Where(m => m.HasBody && m.Name == "ReadObjectFromByteArray"))
            foreach (Instruction i in m.Body.Instructions.ToArray())
            {
                var callee = i.Operand as MethodReference;
                if (callee == null || callee.Name != "GetTypeFromCLSID") continue;
                m.Body.GetILProcessor().InsertAfter(i, Instruction.Create(OpCodes.Ldnull));
                i.OpCode = OpCodes.Pop;
                i.Operand = null;
                n++;
            }
        if (n != 1) errors.Add("ADDRESSABLES " + n + " GUID lookups, not 1");
        log.Add("ADDRESSABLES " + n + " GUID lookup read as null");
        return n;
    }
}
