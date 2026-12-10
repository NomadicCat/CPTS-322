using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class InteractableObject : MonoBehaviour
{
    private float MOVE_SPEED = 10;
    private float ROTATION_SPEED = 10;
    private float MAX_INSPECT_ANGLE = 45;

    public string objectName;
    [SerializeField] private bool isMurderWeapon;
    [SerializeField] private string messageOfInterest;
    [SerializeField] private Collider meshCollider;
    [SerializeField] private Transform pointOfInterest;
    [SerializeField] private GameObject bloodSplatter;

    private bool isPickedUp;
    private bool canRevealMessage;
    private bool hasRevealedMessage;
    private Vector3 defaultPosition;
    private Quaternion defaultRotation;
    private TextMeshProUGUI poiMessage;
    private TextMeshProUGUI objectHeader;

    public bool IsMurderWeapon
    {
        get => isMurderWeapon;
        set
        {
            isMurderWeapon = value;
            UpdateBloodDecal();
        }
    }

    private void Awake()
    {
        poiMessage = GameObject.Find("Point of Interest Message").GetComponent<TextMeshProUGUI>();
        objectHeader = GameObject.Find("Object Header").GetComponent<TextMeshProUGUI>();
    }

    private void Start()
    {
        defaultPosition = transform.position;
        defaultRotation = transform.rotation;
        UpdateBloodDecal();
    }

    private void UpdateBloodDecal()
    {
        if (bloodSplatter != null)
            bloodSplatter.SetActive(isMurderWeapon);
    }

    private void Update()
    {
        if(!isPickedUp)
        {
            transform.position = Vector3.Lerp(transform.position, defaultPosition, Time.deltaTime * MOVE_SPEED);
            transform.rotation = Quaternion.Lerp(transform.rotation, defaultRotation, Time.deltaTime * ROTATION_SPEED);
        }

        Camera mainCamera = Camera.main;
        canRevealMessage = isPickedUp && isMurderWeapon &&
            pointOfInterest != null &&
            mainCamera != null &&
            Vector3.Angle(
                pointOfInterest.forward,
                mainCamera.transform.position - pointOfInterest.position) <= MAX_INSPECT_ANGLE;

        if(canRevealMessage)
        {
            poiMessage.transform.position = Camera.main.WorldToScreenPoint(pointOfInterest.position);
            if(Input.GetKeyDown(KeyCode.Space))
            {
                hasRevealedMessage = true;
            }

            if(hasRevealedMessage)
                poiMessage.text = messageOfInterest;
            else
                poiMessage.text = "[SPACE]";
        }
        else
        {
            hasRevealedMessage = false;
            if(isPickedUp) poiMessage.text = "";
        }
    }

    public void PutDown()
    {
        isPickedUp = false;
        meshCollider.enabled = true;
        objectHeader.text = "";
        poiMessage.text = "";
    }

    public void PickUp()
    {
        isPickedUp = true;
        meshCollider.enabled = false;
        objectHeader.text = objectName;
    }
}
