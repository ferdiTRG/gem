using UnityEngine;

public class Bootstrap : MonoBehaviour
{
    void Awake() { if (GetComponent<NCGGreybox>() == null) gameObject.AddComponent<NCGGreybox>(); }
}
