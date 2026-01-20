
using UnityEngine;
using System.Collections.Generic;

public class ConveyorBelt : MonoBehaviour
{
    [Header("Conveyor Settings")]
    public Vector3 conveyorDirection = Vector3.right;
    public float conveyorSpeed = 25f;
    public float kinematicObjectSpeed = 2f; 
    public LayerMask affectedLayers = -1;
    
    private List<Rigidbody2D> physicsObjects = new List<Rigidbody2D>(); 
    private List<Transform> kinematicObjects = new List<Transform>(); 

    void Start()
    {
        conveyorDirection = conveyorDirection.normalized;
    }

    void FixedUpdate()
    {
        foreach (Rigidbody2D rb in physicsObjects)
        {
            if (rb != null && !rb.isKinematic)
            {
                Vector2 force2D = new Vector2(conveyorDirection.x, conveyorDirection.y) * conveyorSpeed;
                rb.AddForce(force2D, ForceMode2D.Force);
            }
            else if (rb != null && rb.isKinematic)
            {
                if (!kinematicObjects.Contains(rb.transform))
                {
                    kinematicObjects.Add(rb.transform);
                }
            }
        }
        
        physicsObjects.RemoveAll(rb => rb == null || rb.isKinematic);
    }

    void Update()
    {
        float moveDistance = kinematicObjectSpeed * Time.deltaTime;
        Vector3 movement = conveyorDirection * moveDistance;

        foreach (Transform obj in kinematicObjects)
        {
            if (obj != null)
            {
                obj.position += movement;
            }
        }
        
        kinematicObjects.RemoveAll(t => t == null);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (((1 << other.gameObject.layer) & affectedLayers) != 0)
        {
            Rigidbody2D rb = other.GetComponent<Rigidbody2D>();
            
            if (rb != null)
            {
                if (rb.isKinematic)
                {
                    if (!kinematicObjects.Contains(other.transform))
                    {
                        kinematicObjects.Add(other.transform);
                    }
                }
                else
                {
                    if (!physicsObjects.Contains(rb))
                    {
                        physicsObjects.Add(rb);
                    }
                }
            }
            else
            {
                if (!kinematicObjects.Contains(other.transform))
                {
                    kinematicObjects.Add(other.transform);
                }
            }
        }
    }

    void OnTriggerExit2D(Collider2D other)
    {
        Rigidbody2D rb = other.GetComponent<Rigidbody2D>();
        
        if (rb != null && physicsObjects.Contains(rb))
        {
            physicsObjects.Remove(rb);
        }
        
        if (kinematicObjects.Contains(other.transform))
        {
            kinematicObjects.Remove(other.transform);
        }
    }
}