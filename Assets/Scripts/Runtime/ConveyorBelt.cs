
using UnityEngine;
using System.Collections.Generic;
using ThiccTapeman.Mask;

public class ConveyorBelt : MonoBehaviour
{
    public enum ActivityMode
    {
        ActiveInDark,
        ActiveInLight,
        AlwaysActive,
        ActiveWithButton
    }

    [Header("Conveyor Settings")]
    public Vector3 conveyorDirection = Vector3.right;
    public float conveyorSpeed = 25f;
    public float kinematicObjectSpeed = 2f; 
    public LayerMask affectedLayers = -1;

    [Header("Light Sensors")]
    public List<IsInLight> sensorPool = new List<IsInLight>();
    public ActivityMode activityMode = ActivityMode.ActiveInLight;
    
    private List<Rigidbody2D> physicsObjects = new List<Rigidbody2D>(); 
    private List<Transform> kinematicObjects = new List<Transform>(); 
    private readonly List<IsInLight> freeSensors = new List<IsInLight>();
    private readonly Dictionary<Transform, IsInLight> assignedSensors = new Dictionary<Transform, IsInLight>();
    private bool buttonActive;

    void Start()
    {
        conveyorDirection = conveyorDirection.normalized;
        RefreshSensorPool();
    }

    void FixedUpdate()
    {
        foreach (Rigidbody2D rb in physicsObjects)
        {
            if (rb != null && !rb.isKinematic)
            {
                if (CanMoveObject(rb.transform))
                {
                    Vector2 dir = new Vector2(conveyorDirection.x, conveyorDirection.y);
                    if (dir.sqrMagnitude < 0.0001f) continue;
                    dir.Normalize();
                    Vector2 current = rb.linearVelocity;
                    Vector2 along = Vector2.Dot(current, dir) * dir;
                    Vector2 perp = current - along;
                    Vector2 target = perp + dir * conveyorSpeed;
                    rb.linearVelocity = target;
                }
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
                if (CanMoveObject(obj))
                {
                    obj.position += movement;
                }
            }
        }
        
        CleanupNulls();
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

            EnsureSensorAssigned(other.transform);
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

        ReleaseSensor(other.transform);
    }

    private void RefreshSensorPool()
    {
        freeSensors.Clear();
        for (int i = 0; i < sensorPool.Count; i++)
        {
            IsInLight sensor = sensorPool[i];
            if (sensor == null) continue;
            if (!freeSensors.Contains(sensor))
            {
                freeSensors.Add(sensor);
            }
            if (sensor.transform.parent != transform)
            {
                sensor.transform.SetParent(transform, false);
            }
        }
    }

    private void EnsureSensorAssigned(Transform target)
    {
        if (target == null || assignedSensors.ContainsKey(target))
        {
            return;
        }

        if (freeSensors.Count == 0)
        {
            return;
        }

        IsInLight sensor = freeSensors[0];
        freeSensors.RemoveAt(0);
        assignedSensors[target] = sensor;
        sensor.transform.SetParent(transform, false);
        sensor.transform.localRotation = Quaternion.identity;
        sensor.gameObject.SetActive(true);
        UpdateSensorPosition(target, sensor);
    }

    private void ReleaseSensor(Transform target)
    {
        if (target == null)
        {
            return;
        }

        if (!assignedSensors.TryGetValue(target, out IsInLight sensor))
        {
            return;
        }

        assignedSensors.Remove(target);
        if (sensor != null)
        {
            sensor.ClearLightState();
            sensor.transform.SetParent(transform, false);
            sensor.transform.localPosition = Vector3.zero;
            sensor.transform.localRotation = Quaternion.identity;
            sensor.gameObject.SetActive(false);
            if (!freeSensors.Contains(sensor))
            {
                freeSensors.Add(sensor);
            }
        }
    }

    private bool CanMoveObject(Transform target)
    {
        if (target == null)
        {
            return false;
        }

        if (activityMode == ActivityMode.AlwaysActive)
        {
            return true;
        }

        if (activityMode == ActivityMode.ActiveWithButton)
        {
            return buttonActive;
        }

        if (!assignedSensors.TryGetValue(target, out IsInLight sensor))
        {
            EnsureSensorAssigned(target);
            assignedSensors.TryGetValue(target, out sensor);
        }

        if (sensor == null || !sensor.isActiveAndEnabled)
        {
            ReleaseSensor(target);
            return false;
        }

        UpdateSensorPosition(target, sensor);

        bool isLit = sensor.IsLit;
        return activityMode == ActivityMode.ActiveInLight ? isLit : !isLit;
    }

    public void OnButtonOn()
    {
        buttonActive = true;
    }

    public void OnButtonOff()
    {
        buttonActive = false;
    }

    public bool IsConveyorActive()
    {
        if (activityMode == ActivityMode.AlwaysActive)
        {
            return true;
        }

        if (activityMode == ActivityMode.ActiveWithButton)
        {
            return buttonActive;
        }

        bool isLit = GetConveyorLightState();
        return activityMode == ActivityMode.ActiveInLight ? isLit : !isLit;
    }

    public bool GetConveyorLightState()
    {
        IsInLight sensor = GetAnySensor();
        return sensor != null && sensor.IsLit;
    }

    private IsInLight GetAnySensor()
    {
        var assignedKeys = new List<Transform>(assignedSensors.Keys);
        for (int i = 0; i < assignedKeys.Count; i++)
        {
            Transform key = assignedKeys[i];
            if (key == null || !assignedSensors.TryGetValue(key, out IsInLight sensor) || sensor == null)
            {
                assignedSensors.Remove(key);
                continue;
            }

            if (!sensor.isActiveAndEnabled)
            {
                assignedSensors.Remove(key);
                continue;
            }

            return sensor;
        }

        for (int i = 0; i < sensorPool.Count; i++)
        {
            IsInLight sensor = sensorPool[i];
            if (sensor != null && sensor.isActiveAndEnabled)
            {
                return sensor;
            }
        }

        return null;
    }

    private void CleanupNulls()
    {
        for (int i = kinematicObjects.Count - 1; i >= 0; i--)
        {
            if (kinematicObjects[i] == null)
            {
                kinematicObjects.RemoveAt(i);
            }
        }

        for (int i = physicsObjects.Count - 1; i >= 0; i--)
        {
            Rigidbody2D rb = physicsObjects[i];
            if (rb == null)
            {
                physicsObjects.RemoveAt(i);
            }
        }

        var assignedKeys = new List<Transform>(assignedSensors.Keys);
        for (int i = 0; i < assignedKeys.Count; i++)
        {
            Transform key = assignedKeys[i];
            IsInLight sensor = null;
            bool hasSensor = key != null && assignedSensors.TryGetValue(key, out sensor);

            if (key == null || !hasSensor || sensor == null)
            {
                if (hasSensor && sensor != null)
                {
                    sensor.ClearLightState();
                    sensor.transform.SetParent(transform, false);
                    sensor.transform.localPosition = Vector3.zero;
                    sensor.transform.localRotation = Quaternion.identity;
                    sensor.gameObject.SetActive(false);
                    if (!freeSensors.Contains(sensor))
                    {
                        freeSensors.Add(sensor);
                    }
                }
                assignedSensors.Remove(key);
            }
        }

        for (int i = freeSensors.Count - 1; i >= 0; i--)
        {
            if (freeSensors[i] == null)
            {
                freeSensors.RemoveAt(i);
            }
        }
    }

    private void UpdateSensorPosition(Transform target, IsInLight sensor)
    {
        if (target == null || sensor == null) return;

        Vector3 targetPos = target.position;
        Collider2D targetCollider = target.GetComponent<Collider2D>();
        if (targetCollider == null)
        {
            targetCollider = target.GetComponentInChildren<Collider2D>();
        }

        float colliderX = targetPos.x;
        float colliderY = targetPos.y;
        if (targetCollider != null)
        {
            Vector3 center = targetCollider.bounds.center;
            colliderX = center.x;
            colliderY = center.y;
        }

        bool horizontal = Mathf.Abs(conveyorDirection.x) >= Mathf.Abs(conveyorDirection.y);
        Vector3 desiredWorld;
        if (horizontal)
        {
            desiredWorld = new Vector3(targetPos.x, colliderY, targetPos.z);
        }
        else
        {
            desiredWorld = new Vector3(colliderX, targetPos.y, targetPos.z);
        }

        sensor.transform.position = desiredWorld;
    }
}
