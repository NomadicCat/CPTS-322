using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum PlayerMovementType
{
    WASD,
    PointAndClick
}

public class Player : MonoBehaviour
{
    // VARIABLES ==========================================================================
    #region Variables
    [Header("Movement Type")]
    [SerializeField] private PlayerMovementType movementType;

    [Header("Camera Movement")]
    [SerializeField] private float lookSpeed;
    [SerializeField] private float bobSpeed;
    [SerializeField] private float bobAmplitude;
    [SerializeField] private float bobSmoothing;

    [Header("WASD Movement")]
    [SerializeField] private float moveSpeed;
    [SerializeField] private float moveAcceleration;

    [Header("Point And Click Movement")]
    [SerializeField] private int startingMoveCount;
    [SerializeField] private float teleportSpeed;
    
    [Header("Object Interaction")]
    [SerializeField] private float objectRotationSpeed;
    [SerializeField] private float objectMoveSpeed;
    [SerializeField] private float objectScaleSpeed;
    [SerializeField] private float interactionDistance;
    [SerializeField] private LayerMask whatIsObject;

    [Header("References")]
    [SerializeField] private Transform cameraHolder;
    [SerializeField] private Transform cameraAnchor;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private Transform orientation;
    [SerializeField] private Transform objectHolder;
    [SerializeField] private Rigidbody rb;

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI moveCounter;
    [SerializeField] private TextMeshProUGUI message;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip footstepSound;

    private int moveCount;
    private bool movementLocked;
    private float wasdMoveTimer;
    private float lookX;
    private float lookY;
    private float cameraBob;
    private Vector3 moveVector;
    private Vector3 moveDirection;
    private MovementNode targetNode;
    private InteractableObject heldObject;
    #endregion


    public int GetMoveCount()
    {
        return moveCount;
    }
    private void Start()
    {
        moveCount = startingMoveCount;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        lookX = cameraHolder.transform.localRotation.y;
        lookY = cameraHolder.transform.localRotation.x;
    }

    private void Update()
    {
        if (PauseMenu.InputBlocked || movementLocked)
        {
            StopMovement();
            return;
        }

        if (movementType == PlayerMovementType.WASD)
            SpendWASDMoves(Time.deltaTime);

        message.text = "";
        moveCounter.text = "Moves Remaining: " + moveCount;
        if (moveCount <= 0)
        {
            FinishInvestigation();
            return;
        }

        // CAMERA ===============================================================================
        #region Camera

        // camera look
        if(heldObject == null)
        {
            lookX += Input.GetAxis("Mouse X") * PlayerPrefs.GetFloat("sensitivity", lookSpeed);
            lookY -= Input.GetAxis("Mouse Y") * PlayerPrefs.GetFloat("sensitivity", lookSpeed);
            lookY = Mathf.Clamp(lookY, -90, 90);

            cameraHolder.transform.localRotation = Quaternion.Euler(new Vector3(lookY, lookX, 0));
            orientation.localRotation = Quaternion.Euler(new Vector3(0, lookX, 0));            
        }

        cameraHolder.position = cameraAnchor.position;

        // camera animation
        int doCameraBob = moveDirection != Vector3.zero ? 1 : 0;
        float bobPosition = (float)Math.Sin(Time.time * bobSpeed);
        cameraBob = Mathf.Lerp(cameraBob, bobPosition * bobAmplitude * doCameraBob, Time.deltaTime * bobSmoothing);
        cameraTransform.localPosition = new Vector3(0, cameraBob, 0);

        #endregion

        // MOVEMENT ============================================================================
        #region Movement
        
        // WASD movement
        if(movementType == PlayerMovementType.WASD)
        {
            float vertical = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f)
                - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            float horizontal = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f)
                - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            moveDirection = orientation.forward * vertical + orientation.right * horizontal;
            moveVector = moveDirection == Vector3.zero
                ? Vector3.zero
                : Vector3.Lerp(moveVector, moveDirection * moveSpeed, Time.deltaTime * moveAcceleration);
            rb.velocity = moveVector;
        }

        // point and click movement
        if(movementType == PlayerMovementType.PointAndClick)
        {
            RaycastHit nodeHit;
            if(Physics.Raycast(cameraTransform.position, cameraTransform.forward, out nodeHit, Mathf.Infinity, whatIsObject, QueryTriggerInteraction.Collide))
            {
                if(nodeHit.collider.tag == "MovementNode")
                {
                    message.text = "Click To Move";

                    if(Input.GetKeyDown(KeyCode.Mouse0))
                    {       
                        MovementNode movementNode = nodeHit.collider.GetComponent<MovementNode>();
                        if(movementNode != null)
                        {
                            if(targetNode != null) targetNode.LeaveNode();
                            targetNode = movementNode;
                            targetNode.EnterNode();

                            audioSource.PlayOneShot(footstepSound);

                            // Complete the final selected move before locking movement.
                            if (moveCount == 1) transform.position = targetNode.transform.position;
                            ReduceMoveCount();
                        }
                    }
                }
            }

            if(targetNode != null)
            {
                transform.position = Vector3.Lerp(transform.position, targetNode.transform.position, Time.deltaTime * teleportSpeed);
            }
        }

        #endregion

        // INTERACTION ============================================================================
        #region Interaction

        // release object
        bool hasPutDownObject = false;
        if(heldObject != null && Input.GetKeyDown(KeyCode.Mouse0))
        {
            heldObject.PutDown();
            heldObject = null;
            hasPutDownObject = true;
            ReduceMoveCount();
        }

        // pickup object
        RaycastHit objectHit;
        if(Physics.Raycast(cameraTransform.position, cameraTransform.forward, out objectHit, interactionDistance, whatIsObject, QueryTriggerInteraction.Collide))
        {
            if(objectHit.collider.tag == "Object" && heldObject == null)
            {
                message.text = "Click To Inspect";

                if(Input.GetKeyDown(KeyCode.Mouse0) && heldObject == null && !hasPutDownObject)
                {
                    InteractableObject targetObject = objectHit.collider.GetComponent<InteractableObject>();
                    if(targetObject != null)
                    {
                        heldObject = targetObject;
                        heldObject.PickUp();
                    }
                }
            }
        }        

        // inspect object
        if(heldObject != null)
        {
            heldObject.transform.position = Vector3.Lerp(heldObject.transform.position, objectHolder.position, Time.deltaTime * objectMoveSpeed);

            heldObject.transform.Rotate(cameraTransform.up, -Input.GetAxis("Mouse X") * objectRotationSpeed, Space.World);
            heldObject.transform.Rotate(cameraTransform.right, Input.GetAxis("Mouse Y") * objectRotationSpeed, Space.World);
        }

        #endregion

    }

    private void ReduceMoveCount()
    {
        moveCount--;
        moveCounter.text = "Moves Remaining: " + moveCount;
        if (moveCount <= 0)
        {
            FinishInvestigation();
            return;
        }        
    }

    private void StopMovement()
    {
        moveDirection = Vector3.zero;
        moveVector = Vector3.zero;
        if (rb != null && !rb.isKinematic)
            rb.velocity = Vector3.zero;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            StopMovement();
    }

    private void OnDisable()
    {
        StopMovement();
    }

    public void LockMovement()
    {
        if (movementLocked)
            return;

        movementLocked = true;
        StopMovement();
        if (moveCounter != null)
            moveCounter.text = "Moves Remaining: " + moveCount;
        if (message != null)
            message.text = "";
        if (rb != null)
        {
            rb.isKinematic = true;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void FinishInvestigation()
    {
        LockMovement();
        if (GameManager.Instance == null)
        {
            Debug.LogError("Player: no GameManager is available to end the investigation.", this);
            return;
        }
        GameManager.Instance.ShowOutOfMoves(this);
    }

    private void SpendWASDMoves(float elapsed)
    {
        if (moveCount <= 0)
            return;

        wasdMoveTimer += elapsed;
        int movesSpent = Mathf.Min(moveCount, Mathf.FloorToInt(wasdMoveTimer));
        moveCount -= movesSpent;
        wasdMoveTimer -= movesSpent;
    }
    
}
