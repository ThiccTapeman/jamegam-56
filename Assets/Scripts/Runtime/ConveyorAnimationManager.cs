using UnityEngine;
public class ConveyorAnimationManager : MonoBehaviour
{
    [Header("Animators")]
    [SerializeField] private Animator lightAnimator;
    [SerializeField] private Animator darkAnimator;

    [Header("Conveyor")]
    [SerializeField] private ConveyorBelt conveyor;

    [Header("Sprites")]
    [SerializeField] private SpriteRenderer[] spriteRenderers;
    [SerializeField] private bool invertSpriteFlip;

    private void Update()
    {
        if (conveyor == null)
        {
            return;
        }

        bool flipX = Mathf.Sign(conveyor.conveyorDirection.x) < 0f;
        if (invertSpriteFlip)
        {
            flipX = !flipX;
        }
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            SpriteRenderer sr = spriteRenderers[i];
            if (sr != null)
            {
                sr.flipX = flipX;
            }
        }

        bool useLight = conveyor.activityMode == ConveyorBelt.ActivityMode.ActiveInLight;
        bool useDark = conveyor.activityMode == ConveyorBelt.ActivityMode.ActiveInDark;

        if (conveyor.activityMode == ConveyorBelt.ActivityMode.AlwaysActive ||
            conveyor.activityMode == ConveyorBelt.ActivityMode.ActiveWithButton)
        {
            bool buttonActive = conveyor.IsConveyorActive();
            useLight = conveyor.activityMode == ConveyorBelt.ActivityMode.AlwaysActive || buttonActive;
            useDark = conveyor.activityMode == ConveyorBelt.ActivityMode.AlwaysActive || buttonActive;
        }

        if (lightAnimator != null)
        {
            lightAnimator.enabled = useLight;
        }

        if (darkAnimator != null)
        {
            darkAnimator.enabled = useDark;
        }
    }

    public void OnButtonOn() => conveyor?.OnButtonOn();

    public void OnButtonOff() => conveyor?.OnButtonOff();
}
