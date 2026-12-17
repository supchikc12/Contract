using UnityEngine;

// Звуковые заглушки оружия. Если клип не назначен — тишина.
// Ставится на Player (добавляется автоматически) и подключается к
// стрельбе, перезарядке и доставанию/убиранию оружия.
public class WeaponAudio : MonoBehaviour
{
    [Header("Выстрел")]
    public AudioClip shotClip;
    public AudioClip dryFireClip;

    [Header("Перезарядка")]
    public AudioClip reloadStartClip;
    public AudioClip reloadInsertClip;

    [Header("Доставание/убирание")]
    public AudioClip drawClip;
    public AudioClip holsterClip;

    private AudioSource source;

    // Получает или создаёт заглушку звуков на объекте.
    public static WeaponAudio Ensure(GameObject owner)
    {
        WeaponAudio audio = owner.GetComponent<WeaponAudio>();
        if (audio == null) audio = owner.AddComponent<WeaponAudio>();
        return audio;
    }

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        if (source == null) source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
    }

    public void PlayShot() => PlayOneShot(shotClip);
    public void PlayDryFire() => PlayOneShot(dryFireClip);
    public void PlayReloadStart() => PlayOneShot(reloadStartClip);
    public void PlayReloadInsert() => PlayOneShot(reloadInsertClip);
    public void PlayDraw() => PlayOneShot(drawClip);
    public void PlayHolster() => PlayOneShot(holsterClip);

    private void PlayOneShot(AudioClip clip)
    {
        if (clip == null || source == null) return;
        source.PlayOneShot(clip);
    }
}
