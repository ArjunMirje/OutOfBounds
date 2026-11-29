using UnityEngine;

// The Animator lives on Visual, while combat lives on its parent.
public class BossWaveAnimationEvents : MonoBehaviour
{
    public void ReleaseSwordWave()
    {
        GetComponentInParent<BlackKnightBoss>()?.ReleaseSwordWave();
    }
}
