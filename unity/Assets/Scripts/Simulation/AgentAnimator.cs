using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Drives the character's idle/run animation from how fast its NavMeshAgent is moving.
/// Sits on the character model (child of the occupant); the Animator Controller needs a float parameter "Speed".
/// </summary>
[RequireComponent(typeof(Animator))]
public class AgentAnimator : MonoBehaviour
{
    static readonly int SpeedParam = Animator.StringToHash("Speed");

    Animator _animator;
    NavMeshAgent _nav;

    void Awake()
    {
        _animator = GetComponent<Animator>();
        _nav = GetComponentInParent<NavMeshAgent>();
    }

    void Update()
    {
        float speed = (_nav != null && _nav.enabled) ? _nav.velocity.magnitude : 0f;
        _animator.SetFloat(SpeedParam, speed);
    }
}
