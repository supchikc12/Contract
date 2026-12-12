using UnityEngine;

// ѕул€: летит по пр€мой с sweep-проверкой (чтобы не туннелировать на высокой
// скорости), наносит урон част€м тела через BodyPartHealth.
// ¬изуал Ч заглушка-сфера, пока нет моделей.
public class Projectile : MonoBehaviour
{
    private const float LifeTime = 5f;
    private const float Radius = 0.02f;

    private Vector3 direction;
    private float speed;
    private float damage;
    private float penetration;
    private Transform shooterRoot;
    private int layerMask;

    private float life;

    // —оздаЄт пулю в точке position. ѕоворот и визуал Ч заглушка.
    public static Projectile Fire(
        Vector3 position,
        Vector3 direction,
        float speed,
        float damage,
        float penetration,
        Transform shooterRoot)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Bullet";
        go.transform.position = position;
        go.transform.localScale = Vector3.one * 0.03f;

        // ѕул€ летит вручную Ч коллайдер примитива не нужен
        Collider collider = go.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        Projectile bullet = go.AddComponent<Projectile>();
        bullet.direction = direction.normalized;
        bullet.speed = Mathf.Max(1f, speed);
        bullet.damage = damage;
        bullet.penetration = penetration;
        bullet.shooterRoot = shooterRoot;
        bullet.layerMask = BuildLayerMask();
        return bullet;
    }

    private static int BuildLayerMask()
    {
        // ѕул€ не летит сквозь UI-слои (3, 5, 6, 7)
        int mask = ~0;
        mask &= ~(1 << 3);
        mask &= ~(1 << 5);
        mask &= ~(1 << 6);
        mask &= ~(1 << 7);
        return mask;
    }

    private void Update()
    {
        life += Time.deltaTime;
        if (life >= LifeTime)
        {
            Destroy(gameObject);
            return;
        }

        float step = speed * Time.deltaTime;
        RaycastHit hit;
        if (Physics.SphereCast(
            transform.position, Radius, direction, out hit, step,
            layerMask, QueryTriggerInteraction.Collide))
        {
            HandleHit(hit);
        }
        else
        {
            transform.position += direction * step;
        }
    }

    private void HandleHit(RaycastHit hit)
    {
        // —обственные коллайдеры стрелка пропускаем Ч пул€ летит дальше
        Transform hitTransform = hit.collider.transform;
        if (shooterRoot != null
            && (hitTransform == shooterRoot || hitTransform.IsChildOf(shooterRoot)))
        {
            transform.position = hit.point + direction * 0.05f;
            return;
        }

        BodyPartHealth part = hit.collider.GetComponentInParent<BodyPartHealth>();
        if (part != null)
        {
            DamageInfo info = new DamageInfo(damage, DamageType.Ballistic, part.PartType, shooterRoot)
            {
                penetration = penetration
            };

            part.ApplyDamage(info);
            Debug.Log("ѕул€ попала: " + part.PartType + " урон=" + info.amount);
        }

        Destroy(gameObject);
    }
}
