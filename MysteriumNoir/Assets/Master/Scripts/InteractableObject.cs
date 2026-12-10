using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InteractableObject : MonoBehaviour
{
    private float MOVE_SPEED = 10;
    private float ROTATION_SPEED = 10;

    public string objectName;
    [SerializeField] private Collider meshCollider;
    [SerializeField] public bool isMurderWeapon;
    private bool isPickedUp;
    private Vector3 defaultPosition;
    private Quaternion defaultRotation;

    private void Start()
    {
        defaultPosition = transform.position;
        defaultRotation = transform.rotation;
    }

    private void Update()
    {
        if(!isPickedUp)
        {
            transform.position = Vector3.Lerp(transform.position, defaultPosition, Time.deltaTime * MOVE_SPEED);
            transform.rotation = Quaternion.Lerp(transform.rotation, defaultRotation, Time.deltaTime * ROTATION_SPEED);
        }
    }

    public void PutDown()
    {
        isPickedUp = false;
        meshCollider.enabled = true;
    }

    public void PickUp()
    {
        isPickedUp = true;
        meshCollider.enabled = false;
    }
}
