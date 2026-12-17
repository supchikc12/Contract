using UnityEngine;

// Верстак: триггер-зона, внутри которой по клавише открывается окно ремонта
// (и инвентарь игрока рядом). Сам UI живёт в WorkbenchUI.
[RequireComponent(typeof(WorkbenchUI))]
public class Workbench : MonoBehaviour
{
    [SerializeField] private KeyCode interactKey = KeyCode.F;
    [SerializeField] private WorkbenchUI ui;

    private bool playerInRange;

    private void Awake()
    {
        Collider zone = GetComponent<Collider>();
        if (zone == null) zone = gameObject.AddComponent<BoxCollider>();
        zone.isTrigger = true;

        // Триггер с CharacterController срабатывает только при kinematic Rigidbody.
        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null) body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        if (ui == null) ui = GetComponent<WorkbenchUI>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerMotor>() != null)
            playerInRange = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<PlayerMotor>() != null)
            playerInRange = false;
    }

    private void Update()
    {
        if (playerInRange && Input.GetKeyDown(interactKey))
        {
            if (ui != null) ui.Toggle();
        }
    }
}
