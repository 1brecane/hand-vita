// Jumping after a talk. The game turns it off when the player enters the zone of an NPC with a speech bubble, where the
// button turns the bubble's pages, and turns it on again as the player leaves only if the talk is going on just then:
// otherwise it stays off until the next level. Here it comes back once no bubble is open, or once the player is away from
// where it went off: the game also goes on taking a bubble for open when its talk starts just as the player walks off.
// Also writes to the log why a press of the button gave no jump.
using UnityEngine;

public class JumpProbe : MonoBehaviour
{
    const int JumpAction = 2, JumpInput = 2, JumpHeld = 3;   // Rewired's action, and the game's two inputs made from it
    const float Wait = 0.3f, Away = 8f;     // Away: from where a talk's zone was entered, in the world's units

    UserControllableSimple player;
    ClassicJumpHandler jump;
    float nextSearch, pressed = -1f, offSince = -1f;
    Vector2 offAt;
    bool jumped;
    string before;
    int left = 200, leftWaiting = 10;     // lines; in the state Wait (a dialogue) no jump is as it should be

    void Update()
    {
        float now = Time.unscaledTime;
        if (player == null || jump == null)
        {
            pressed = -1f;
            if (now < nextSearch) return;
            nextSearch = now + 0.5f;
            foreach (UserControllableSimple u in PlayerSpawner.SpawnedPlayers)     // no search among all the objects
            {
                if (u == null || u.PlayerInput == null) continue;
                jump = u.transform.root.GetComponentInChildren<ClassicJumpHandler>();
                if (jump != null) { player = u; break; }
            }
            return;
        }
        if (jump.CanJump) offSince = -1f;
        else if (offSince < 0f)
        {
            offSince = now;
            offAt = player.transform.position;
        }
        else if (now - offSince > 0.5f && (!InBubble() || ((Vector2)player.transform.position - offAt).sqrMagnitude > Away * Away))
        {
            Debug.LogWarning("JumpProbe: jumping was still off with no speech bubble near; on again. " + State());
            jump.CanJump = true;
            offSince = -1f;
        }
        if (left <= 0) return;
        if (pressed >= 0f)
        {
            if (jump.IsJumping) jumped = true;
            if (now - pressed < Wait) return;
            pressed = -1f;
            if (jumped) return;
            if (before.StartsWith("state Wait,") && --leftWaiting < 0) return;
            left--;
            Debug.LogWarning("JumpProbe: no jump. At the press: " + before + " | after: " + State());
        }
        else if (player.PlayerInput != null && player.PlayerInput.GetButtonDown(JumpAction))
        {
            pressed = now;
            before = State();
            jumped = jump.IsJumping && !player.movementHandler.GetIsGrounded();
        }
    }

    static bool InBubble()
    {
        Magic.UI.DialogManagerUI ui = Magic.UI.DialogManagerUI.singleton;
        return ui != null && ui.IsInBubbleDialog;
    }

    string State()
    {
        GenericInputHandler input = player.inputHandler;
        GroundCheck ground = player.transform.root.GetComponentInChildren<GroundCheck>();
        InputBuffer buffer = player.transform.root.GetComponentInChildren<InputBuffer>();
        return "state " + player.Statemachine.GetLowestActiveStateTag()
            + ", grounded " + player.movementHandler.GetIsGrounded()
            + ", colliders " + (ground == null ? "-" : ground.ColCount() + "-" + ground.ExcludeList.Count)
            + ", jumping " + jump.IsJumping
            + ", jumps " + jump.AvailableJumps + "/" + jump.MaxPossibleJumps
            + ", canJump " + jump.CanJump + ", bubble " + InBubble()
            + ", move " + player.movementHandler.CanPerformNormalMovement
            + ", disabled " + input.GetDisabledInputValue(JumpInput, DisabledType.none)
            + ", held " + input.GetInputValue(JumpHeld, DisabledType.none, false)
            + ", buffer " + (buffer == null ? "-" : buffer.InputCount.ToString())
            + ", noInput " + InputHandlerHelper.NoInput
            + ", attack " + ((ClassicFightComponent)player.fight).IsInAtk
            + ", time " + Time.timeScale
            + ", at " + player.transform.position;
    }
}
