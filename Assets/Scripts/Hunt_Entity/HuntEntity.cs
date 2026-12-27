using UnityEngine;
using UnityEngine.AI;

public class HuntEntity : MonoBehaviour
{
    [SerializeField] protected int health = 100;
    [SerializeField] protected float speed = 10f;
    [SerializeField] protected float ChasingSpeed = 15f;
    [SerializeField] protected int damage = 10;
    protected Rigidbody rb;

    [Header("__________________AI_SETTINGS__________________")]
    //AI Settings
    public int currentPointIndex = 0;
    public Vector3 currentTarget;
    public float positionThreshold = 2f;
    public float idleTime = 2f;
    public float attackDistance = 1f;
    public float maxVisionDistance = 40f;
    public LayerMask playerLayer;

    public Transform[] patrolPoints;
    private float idleTimeCounter = 0f;
    protected Transform playerTransform;
    private bool canSeePlayer = false;
    private Vector3 lastPlayerPos;

    private NavMeshAgent agent;

    [SerializeField] private AudioSource soundSource;
    [SerializeField] private AudioSource roarAudioSouce;
    [SerializeField] private AudioClip footstep;
    [SerializeField] private AudioClip roar;

    private bool canRoar = true;
    public enum states { Patroling, Chasing, Attacking, dead }
    public states currentState = states.Patroling;

    private bool playerCaught = false;
    void sfx(AudioSource source, AudioClip clip)
    {
        source.clip = clip;
        source.Play();

    }
    // Start is called once before the first xecution of Update after the MonoBehaviour is created
    void Start()
    {
        currentState = states.Patroling;
        rb = GetComponent<Rigidbody>();
        agent = GetComponent<NavMeshAgent>();
        playerTransform = GameObject.FindGameObjectWithTag("Player").transform;
        if (playerTransform == null)
        {
            Debug.Log("Player not found in the scene. Please make sure there is a GameObject with the tag 'Player'.");
        }


        currentTarget = patrolPoints[0].position;
    }

    // Update is called once per frame
    void Update()
    {

        SearchPlayer();

        if (!playerCaught)
        {
            switch (currentState)
            {
                case states.Patroling:
                    Patroling();
                    break;
                case states.Chasing:
                    Chasing();
                    break;
                case states.Attacking:
                    break;
            }
            rb.linearVelocity = Vector3.zero;
            //playFootsteps();

            lookAtPlayer();
            SearchPlayer();
            setLastPlayerPos();

        }
    }

    private void playFootsteps()
    {
        if (!soundSource.isPlaying)
        {
            sfx(soundSource, footstep);
        }
    }

    private void Chasing()
    {

        agent.SetDestination(playerTransform.position);

        
        if (Vector3.Distance(transform.position, playerTransform.position) <= attackDistance && canSeePlayer)
        {
            Debug.Log("Player Caught");
        }
    }
    private void Patroling()
    {
        Debug.Log((Vector3.Distance(currentTarget, transform.position)));



        if (Vector3.Distance(currentTarget, transform.position) < positionThreshold)
        {
            currentPointIndex++;

            currentTarget = patrolPoints[currentPointIndex % patrolPoints.Length].position;
            
            
        }
        else
        {
            agent.SetDestination(currentTarget);
        }
    }
    private void SearchPlayer()
    {
        Vector3 directionToPlayer = playerTransform.position - transform.position;
        directionToPlayer.Normalize();
        Debug.DrawRay(transform.position, directionToPlayer * maxVisionDistance, Color.red);
        if (Physics.Raycast(transform.position, directionToPlayer.normalized, out RaycastHit hit, maxVisionDistance, playerLayer))
        {
            if (hit.transform.CompareTag("Player"))
            {

                canSeePlayer = true;
                currentState = states.Chasing;
                return;
            }
        }
        currentState = states.Patroling;
        canSeePlayer = false;
    }

    protected void setLastPlayerPos()
    {
        if (canSeePlayer)
        {
            lastPlayerPos = playerTransform.position;
        }
    }

    protected void lookAtPlayer()
    {

        if (canSeePlayer)
        {
            Vector3 direction = playerTransform.position - transform.position;
            direction.y = 0; // Keep the enemy upright
            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 5f);
            }
        }
    }
}