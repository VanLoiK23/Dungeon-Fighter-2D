using UnityEngine;

public class TransitionTwoBehaviour : StateMachineBehaviour
{
    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        PlayerController player = ResolvePlayerController(animator);
        if (player == null) return;

        player.canReceiveInput = true;
    }

    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        PlayerController player = ResolvePlayerController(animator);
        if (player == null) return;

        if (player.inputReceived)
        {
            animator.SetTrigger("AttackThree"); // Kích hoạt đòn thứ 3
            player.inputReceived = false;
            player.canReceiveInput = false;
        }
    }

    private static PlayerController ResolvePlayerController(Animator animator)
    {
        PlayerController controller = animator.GetComponent<PlayerController>();
        return controller != null ? controller : PlayerController.instance;
    }
}