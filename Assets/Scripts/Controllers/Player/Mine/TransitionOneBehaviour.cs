using UnityEngine;

public class TransitionOneBehaviour : StateMachineBehaviour
{
    // Bắt buộc phải có hàm này để mở khóa nhận phím
    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        PlayerController player = ResolvePlayerController(animator);
        if (player == null) return;

        player.canReceiveInput = true;
        // Xóa sạch input cũ rớt lại (nếu có) để tránh lặp đòn
        player.inputReceived = false;
    }

    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        PlayerController player = ResolvePlayerController(animator);
        if (player == null) return;

        if (player.inputReceived)
        {
            animator.SetTrigger("AttackTwo");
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