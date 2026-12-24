using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

// Takes the Steam achievement calls out of Assembly-CSharp. AchievementCheckerSteam.Init keeps its body: with
// LoaderSteam.isLoaded false it reports "not available" to its caller, which is what we want.
static class SteamOut
{
    public static int Run(ModuleDefinition module, List<string> log, List<string> errors)
    {
        const string Steam = "Facepunch.Steamworks.Win32";
        int n = 0;
        foreach (string name in new[] { "AchievementCheckerSteam::GetAchievement", "AchievementCheckerSteam::Unlock", "DA_AchievementManagerHelper::ResetAllAchievements" })
        {
            string[] at = name.Split(new[] { "::" }, System.StringSplitOptions.None);
            TypeDefinition type = module.GetType(at[0]);
            MethodDefinition[] found = type == null ? new MethodDefinition[0] : type.Methods.Where(m => m.Name == at[1]).ToArray();
            if (found.Length == 0) errors.Add("STEAM " + name + ": NO MATCH");
            foreach (MethodDefinition m in found)
            {
                string why = PlatformStubs.Stub(m);
                if (why != null) errors.Add("STEAM " + name + ": " + why);
                else { log.Add("STEAM stub " + m.FullName); n++; }
            }
        }
        return n + PlatformStubs.StubCallsInto(module, Steam, "STEAM", null, log, errors);
    }
}
