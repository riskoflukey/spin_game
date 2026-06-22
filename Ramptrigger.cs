using UnityEngine;

/// <summary>
/// SPINDOWN - Attach to a ramp GameObject.
/// Add a Box Collider set to IsTrigger on the same object.
/// </summary>
public class RampTrigger : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        BikeController bike = other.GetComponent<BikeController>();
        bike?.ApplyRampBoost();
    }
}