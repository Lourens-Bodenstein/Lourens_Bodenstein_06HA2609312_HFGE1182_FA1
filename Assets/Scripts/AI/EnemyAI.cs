using System;
using System.Collections;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

public class EnemyAI : MonoBehaviour
{
    public enum EnemyState { Idle, Patrol, Chase, Attack, Dead }
    [SerializeField] private EnemyState currentState = EnemyState.Idle;
    
    [Header("AI PARAMETERS")]
    [SerializeField] private NavMeshAgent navMeshAgent;
    [SerializeField] private float detectionRange = 10f;
    [SerializeField] private float attackRange = 1f;
    [SerializeField] private float patrolRange = 4f;
    [SerializeField] private float knockbackForce = 5f;
    private Rigidbody rb;

    [Header("ATTACK PARAMETERS")] 
    [SerializeField] private Transform playerTransform;
    [SerializeField] private float damage;

    [Header("AREA RESTRICTION")] 
    [SerializeField] private Transform areaCenter;
    [SerializeField] private float areaRadius = 12f;
    
    private Vector3 target;
    
    

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        navMeshAgent =  GetComponent<NavMeshAgent>();
        rb = GetComponent<Rigidbody>();
        PickNewPatrolPoint();
    }

    // Update is called once per frame
    void Update()
    {
        if (currentState == EnemyState.Dead || navMeshAgent.enabled == false)
        {
            return;
        }

        float distanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);

        // Fix 1: Only set destination ONCE when returning to the area, instead of every frame
        if (Vector3.Distance(transform.position, areaCenter.position) > areaRadius)
        {
            if (navMeshAgent.destination != areaCenter.position)
            {
                navMeshAgent.isStopped = false;
                navMeshAgent.SetDestination(areaCenter.position);
            }
            return;
        }

        // State switching logic
        if (distanceToPlayer <= attackRange)
        {
            currentState = EnemyState.Attack;
        }
        else if (distanceToPlayer <= detectionRange)
        {
            currentState = EnemyState.Chase;
        }
        else
        {
            // Fix 3: Allow the enemy to return to patrolling if the player escapes
            if (currentState == EnemyState.Chase || currentState == EnemyState.Attack)
            {
                currentState = EnemyState.Patrol;
                PickNewPatrolPoint();
            }
        }

        StateHandler();
    }

    public void StateHandler()
    {
        switch (currentState)
        {
            case EnemyState.Idle:
                // Fix 2: Handled via state transitions to avoid coroutine spamming
                break;
            case EnemyState.Patrol:
                PatrolRoutine();
                break;
            case EnemyState.Chase:
                navMeshAgent.isStopped = false;
                navMeshAgent.SetDestination(playerTransform.position);
                break;
            case EnemyState.Attack:
                navMeshAgent.isStopped = true;
                transform.LookAt(playerTransform.position);
                AttackRoutine();
                break;
            case EnemyState.Dead:
                break;
        }
    }

    //PATROL

    public void PatrolRoutine()
    {

        if (navMeshAgent.enabled == false)
        {
            return;
        }
        
        navMeshAgent.isStopped = false;

        if (!navMeshAgent.pathPending && navMeshAgent.remainingDistance < .5f)
        {
            PickNewPatrolPoint();
        }
    }

    public void PickNewPatrolPoint()
    {
        Vector3 randomDirection = Random.insideUnitSphere * patrolRange;
        randomDirection += areaCenter.position;
        
        NavMeshHit hit;

        if (NavMesh.SamplePosition(randomDirection, out hit, patrolRange, NavMesh.AllAreas))
        {
            target = hit.position;
            navMeshAgent.SetDestination(target);
        }
    }

    // Fix 2: Modified Idle function that cleanly switches state without spamming
    public IEnumerator IdleFor(float time)
    {
        currentState = EnemyState.Idle;
        navMeshAgent.isStopped = true;
        yield return new WaitForSeconds(time);
        currentState = EnemyState.Patrol;
        PickNewPatrolPoint();
    }

    //ATTACK

    public void AttackRoutine()
    {
        if (navMeshAgent.enabled == false)
        {
            return;
        }
        
        navMeshAgent.SetDestination(playerTransform.position);
    }

    public IEnumerator Knockback()
    {
        navMeshAgent.enabled = false;
        rb.isKinematic = false;
        rb.useGravity = true;
        
        Vector3 forceDirection = (transform.position - target).normalized;
        forceDirection.y = 0.5f; 

        
        rb.linearVelocity = Vector3.zero;
        rb.AddForce(forceDirection * knockbackForce, ForceMode.Impulse);
        yield return new WaitForSeconds(1f);
        
        navMeshAgent.enabled = true;
        rb.isKinematic = true;
        rb.useGravity = false;
        navMeshAgent.isStopped = false;
    }

    private void OnTriggerEnter(Collider col)
    {
        if (col.gameObject.CompareTag("Player"))
        {
            // 1. Deal damage to the player
            HealthHandler playerHealth = col.gameObject.GetComponent<HealthHandler>();
            if (playerHealth != null)
            {
                playerHealth.DamageHandler("Enemy", damage);
            }

            // 2. Calculate the direction to push the player (away from the enemy)
            Vector3 pushDirection = (col.transform.position - transform.position).normalized;
            pushDirection.y = 0.5f; // Add a slight upward pop

            // 3. Try to push the player's Rigidbody if they have one
            Rigidbody playerRb = col.gameObject.GetComponent<Rigidbody>();
            if (playerRb != null)
            {
                // If the player uses a NavMeshAgent or Character Controller, you may need to disable it briefly
                playerRb.AddForce(pushDirection * knockbackForce, ForceMode.Impulse);
            }
            else
            {
                // Fallback: If your player script has its own custom Knockback function, call it here
                // e.g., col.gameObject.GetComponent<PlayerController>().ApplyKnockback(pushDirection * knockbackForce);
            }

            // 4. Cleanly reset the enemy state back to Chase or Idle briefly so it doesn't instantly hit again
            StartCoroutine(ResetAttackAfterHit());
        }
    }

    private IEnumerator ResetAttackAfterHit()
    {
        currentState = EnemyState.Idle;
        navMeshAgent.isStopped = true;
        yield return new WaitForSeconds(1.5f); // Pause briefly before chasing again
        currentState = EnemyState.Chase;
    }
}
