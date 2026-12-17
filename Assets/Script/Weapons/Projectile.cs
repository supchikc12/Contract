using UnityEngine;

// ѕул€: летит по пр€мой со sweep-проверкой (чтобы не туннелировать на высокой
// скорости), учитывает падение урона с дистанцией, фрагментацию, пробитие
// преп€тствий и наносит урон част€м тела через BodyPartHealth.
// ¬изуал Ч заглушка-сфера, пока нет моделей.
public class Projectile : MonoBehaviour
{
    private const float LifeTime = 5f;
    private const float Radius = 0.02f;
    private const float ObstaclePenetrationCost = 1f;    // расход пробити€ на одно преп€тствие
    private const float PenetrationDamageRetention = 0.6f; // дол€ урона после пробити€ преп€тстви€

    private Vector3 direction;
    private float speed;
    private float baseDamage;          // урон на дуле (уже с эффектами и множителем патрона)
    private float remainingPenetration; // остаток пробити€ (падает после преп€тствий)
    private AmmoData ammo;
    private Transform shooterRoot;
    private int layerMask;

    private float life;
    private float travelledDistance;

    // —оздаЄт пулю в точке position. ѕоворот и визуал Ч заглушка.
    public static Projectile Fire(
        Vector3 position,
        Vector3 direction,
        float speed,
        float damage,
        AmmoData ammo,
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
        bullet.baseDamage = damage;
        bullet.ammo = ammo;
        bullet.remainingPenetration = ammo != null ? Mathf.Max(0f, ammo.penetration) : 0f;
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
        travelledDistance += step;

        RaycastHit hit;
        if (Physics.SphereCast(
            transform.position, Radius, direction, out hit, step,
            layerMask, QueryTriggerInteraction.Collide))
        {
            // false Ч пул€ остановилась на этом попадании.
            if (!HandleHit(hit))
            {
                Destroy(gameObject);
                return;
            }
        }
        else
        {
            transform.position += direction * step;
        }
    }

    // ¬озвращает false, если пул€ дальше не летит.
    private bool HandleHit(RaycastHit hit)
    {
        // —обственные коллайдеры стрелка пропускаем Ч пул€ летит дальше.
        Transform hitTransform = hit.collider.transform;
        if (shooterRoot != null
            && (hitTransform == shooterRoot || hitTransform.IsChildOf(shooterRoot)))
        {
            AdvancePast(hit);
            return true;
        }

        BodyPartHealth part = hit.collider.GetComponentInParent<BodyPartHealth>();
        if (part != null)
        {
            ApplyHitDamage(part);
            return false; // тело Ч конечна€ цель, дальше не летим
        }

        // «емлю/террайн не пробиваем Ч иначе пул€ уйдЄт под карту.
        if (hit.collider is TerrainCollider)
            return false;

        // ѕреп€тствие (стена): пробиваем, если хватает пробити€.
        if (remainingPenetration >= ObstaclePenetrationCost)
        {
            remainingPenetration -= ObstaclePenetrationCost;
            baseDamage *= PenetrationDamageRetention;
            AdvancePast(hit);
            return true;
        }

        return false;
    }

    private void ApplyHitDamage(BodyPartHealth part)
    {
        // ѕадение урона с дистанцией.
        float impact = baseDamage * FalloffMultiplier(travelledDistance);

        // ‘рагментаци€: шанс пули развалитьс€ и нанести доп. урон.
        bool fragmented = ammo != null && ammo.fragmentChance > 0f
            && Random.value < ammo.fragmentChance;
        if (fragmented)
            impact += baseDamage * Mathf.Max(0f, ammo.fragmentBonus);

        DamageInfo info = new DamageInfo(impact, DamageType.Ballistic, part.PartType, shooterRoot)
        {
            penetration = remainingPenetration,
            armorDamage = ammo != null ? ammo.armorDamagePerHit : 0f,
            bleedChance = ammo != null ? ammo.bleedChance : 0f
        };

        part.ApplyDamage(info);
        Debug.Log("ѕул€ попала: " + part.PartType + " урон=" + info.amount);
    }

    private float FalloffMultiplier(float distance)
    {
        if (ammo == null) return 1f;

        float start = Mathf.Max(0f, ammo.damageFalloffStart);
        float end = Mathf.Max(start, ammo.damageFalloffEnd);
        if (end <= start) return 1f;
        if (distance <= start) return 1f;
        if (distance >= end) return ammo.minDamagePercent;

        float t = (distance - start) / (end - start);
        return Mathf.Lerp(1f, ammo.minDamagePercent, t);
    }

    // ѕродвигает пулю за преп€тствие, чтобы не зацепить его повторно.
    private void AdvancePast(RaycastHit hit)
    {
        transform.position = hit.point + direction * (Radius + 0.01f);
    }
}
