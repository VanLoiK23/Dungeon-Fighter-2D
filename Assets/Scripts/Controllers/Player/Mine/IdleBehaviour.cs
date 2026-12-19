using UnityEngine;

public class IdleBehaviour : StateMachineBehaviour
{
    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        PlayerController player = ResolvePlayerController(animator);
        if (player == null) return;

        if (player.inputReceived)
        {
            animator.SetTrigger("AttackOne");
            player.inputReceived = false;
            player.canReceiveInput = false;
        }
    }

    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        PlayerController player = ResolvePlayerController(animator);
        if (player != null)
        {
            // Mở khóa input khi nhân vật quay về đứng yên
            player.canReceiveInput = true;
            player.inputReceived = false;
        }

        // Cực kỳ quan trọng: Reset các trigger cũ để tránh kẹt logic
        animator.ResetTrigger("AttackOne");
        animator.ResetTrigger("AttackTwo");
        animator.ResetTrigger("AttackThree");
    }

    private static PlayerController ResolvePlayerController(Animator animator)
    {
        PlayerController controller = animator.GetComponent<PlayerController>();
        return controller != null ? controller : PlayerController.instance;
    }
}