// The player's immunity to hits. The game gives it at the start of a talk, a door, a teleport or a move and takes it back
// at the end of each; when an end doesn't come, no enemy can hurt the player until the next level. Here it is taken back
// once it has lasted Limit seconds of normal play, and the log says who had given it. That hits take no life is only written to
// the log: the tutorial means it.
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
            immune = 0f;
            Debug.LogWarning("DamageProbe: no hit has counted for " + Limit + " s, state " + state + "; given by " + TakeBack());
        }
        if (health == null || health.CanLooseLife || health.IsDead || state == "Wait") noLoss = 0f;
        else if ((noLoss += Time.deltaTime) > Limit)
        {
            noLoss = float.NegativeInfinity;     // once, until they do again
            Debug.LogWarning("DamageProbe: hits have taken no life for " + Limit + " s, state " + state);
        }
    }

    // Whoever gave it is the key to take it back.
    string TakeBack()
    {
        string by = "";
        foreach (MonoBehaviour m in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
            if (Took(m)) { by += m.GetType().Name + " on " + m.name + "; "; if (receiver.CanReceiveDamage) return by; }
        foreach (ScriptableObject s in Resources.FindObjectsOfTypeAll<ScriptableObject>())
            if (Took(s)) { by += s.GetType().Name + " " + s.name + "; "; if (receiver.CanReceiveDamage) return by; }
        return by + "something else, still there";
    }

    bool Took(object source)
    {
        int before = Count();
        receiver.RemoveInvincibleSource(source, true);
        return Count() != before;
    }

    int Count() { return receiver.CanReceiveDamage ? 0 : 1; }
}
