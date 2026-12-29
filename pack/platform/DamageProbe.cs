// Writes to the log when hits haven't counted, or have taken no life, for Limit seconds of normal play. The game makes the
// player immune at the start of a talk, a door, a teleport or a move and takes it back at the end of each. Looking through
// every object for who had given it never found one (24 tries on the Vita) and stopped the game for 0.4-0.8 s each time.
using UnityEngine;

public class DamageProbe : MonoBehaviour
{
    const float Limit = 10f;

    UserControllableSimple player;
    DamageReceiver receiver;
    GenericControllerHealthManager health;
    float nextSearch, immune, noLoss;

    void Update()
    {
        if (player == null || receiver == null)
        {
            immune = noLoss = 0f;
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 2f;
            foreach (UserControllableSimple u in FindObjectsOfType<UserControllableSimple>())
            {
                if (u.PlayerInput == null) continue;
                receiver = u.transform.root.GetComponentInChildren<DamageReceiver>();
                health = u.transform.root.GetComponentInChildren<GenericControllerHealthManager>();
                if (receiver != null) { player = u; break; }
            }
            return;
        }
        // Time.deltaTime: a pause doesn't count. The states of talks, doors and teleports start the count again.
        string state = player.Statemachine.GetLowestActiveStateTag();
        if (receiver.CanReceiveDamage || state == "Wait" || state == "Teleport" || receiver.IsCaptured) immune = 0f;
        else if ((immune += Time.deltaTime) > Limit)
        {
            immune = float.NegativeInfinity;     // once, until they count again
            Debug.LogWarning("DamageProbe: no hit has counted for " + Limit + " s, state " + state);
        }
        if (health == null || health.CanLooseLife || health.IsDead || state == "Wait") noLoss = 0f;
        else if ((noLoss += Time.deltaTime) > Limit)
        {
            noLoss = float.NegativeInfinity;     // once, until they do again
            Debug.LogWarning("DamageProbe: hits have taken no life for " + Limit + " s, state " + state);
        }
    }
}
