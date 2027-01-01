// Help for test runs, off unless the save folder holds aiuti.txt. Its words: "vita", hits take no life from the player;
// "danni <n>", the player's attacks do n times the damage. Read each time a player appears, so a level change is enough
// after editing it; the game saves as usual.
using System.Globalization;
using System.IO;
using UnityEngine;

public class TestHelp : MonoBehaviour
{
    UserControllableSimple player;
    GenericControllerHealthManager health;
    float nextSearch, damage = 1f;
    bool life;

    void Update()
    {
        if (player == null)
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 0.5f;
            foreach (UserControllableSimple u in PlayerSpawner.SpawnedPlayers)
            {
                if (u == null || u.PlayerInput == null) continue;
                health = u.transform.root.GetComponentInChildren<GenericControllerHealthManager>();
                if (health == null) continue;
                player = u;
                Read();
                if (damage > 1f && u.fight != null)
                {
                    u.fight.OnAttackJustBeforeHitAction -= BeforeHit;
                    u.fight.OnAttackJustBeforeHitAction += BeforeHit;
                }
                break;
            }
            return;
        }
        if (life && health != null && health.CanLooseLife) health.CanLooseLife = false;     // talks and films turn it back on
    }

    // What the player hits takes that many times the damage from then on.
    void BeforeHit(DamageReceiver target, FightCollider with)
    {
        if (damage > 1f && target != null) target.AddDamageModifier(damage, true);     // true: once, however many hits
    }

    void Read()
    {
        life = false;
        damage = 1f;
        string path = Path.Combine(Application.persistentDataPath, "aiuti.txt");
        if (!File.Exists(path)) return;
        string[] words = File.ReadAllText(path).ToLowerInvariant().Split(' ', '\t', '\r', '\n');
        for (int i = 0; i < words.Length; i++)
        {
            float n;
            if (words[i] == "vita") life = true;
            else if (words[i] == "danni" && i + 1 < words.Length
                && float.TryParse(words[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out n)) damage = Mathf.Clamp(n, 1f, 100f);
        }
        Debug.LogWarning("TestHelp: life " + (life ? "never lost" : "as usual") + ", damage x" + damage.ToString(CultureInfo.InvariantCulture));
    }
}
