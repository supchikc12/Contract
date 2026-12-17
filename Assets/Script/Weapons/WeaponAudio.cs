using UnityEngine;

// Звуковые заглушки оружия. Если клип не назначен и включён
// usePlaceholderSounds — звук генерируется процедурно, чтобы выстрел/клик/
// перезарядка не были немыми до появления настоящих клипов. Назначишь клип —
// заглушка перестанет играть.
public class WeaponAudio : MonoBehaviour
{
    [Header("Звуки (пустой клип = процедурная заглушка)")]
    public AudioClip shotClip;
    public AudioClip dryFireClip;
    public AudioClip reloadStartClip;
    public AudioClip reloadInsertClip;
    public AudioClip drawClip;
    public AudioClip holsterClip;

    [Header("Заглушки")]
    [Tooltip("Генерировать звук процедурно, если клип не назначен")]
    public bool usePlaceholderSounds = true;

    private AudioSource source;

    private AudioClip shotPlaceholder;
    private AudioClip dryPlaceholder;
    private AudioClip reloadStartPlaceholder;
    private AudioClip reloadInsertPlaceholder;
    private AudioClip drawPlaceholder;
    private AudioClip holsterPlaceholder;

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

    public void PlayShot() => PlayOneShot(Resolve(shotClip, ref shotPlaceholder, 0));
    public void PlayDryFire() => PlayOneShot(Resolve(dryFireClip, ref dryPlaceholder, 1));
    public void PlayReloadStart() => PlayOneShot(Resolve(reloadStartClip, ref reloadStartPlaceholder, 2));
    public void PlayReloadInsert() => PlayOneShot(Resolve(reloadInsertClip, ref reloadInsertPlaceholder, 3));
    public void PlayDraw() => PlayOneShot(Resolve(drawClip, ref drawPlaceholder, 4));
    public void PlayHolster() => PlayOneShot(Resolve(holsterClip, ref holsterPlaceholder, 5));

    private AudioClip Resolve(AudioClip clip, ref AudioClip placeholder, int kind)
    {
        if (clip != null) return clip;
        if (!usePlaceholderSounds) return null;
        if (placeholder == null) placeholder = GeneratePlaceholder(kind);
        return placeholder;
    }

    private void PlayOneShot(AudioClip clip)
    {
        if (clip == null || source == null) return;
        source.PlayOneShot(clip);
    }

    // Простая процедурная заглушка: шум/тон с быстрым затуханием.
    private static AudioClip GeneratePlaceholder(int kind)
    {
        int sampleRate = 22050;
        float duration, tone, noise, decay;
        switch (kind)
        {
            case 0: duration = 0.07f; tone = 140f; noise = 0.85f; decay = 24f; break; // выстрел
            case 1: duration = 0.03f; tone = 900f; noise = 0.5f;  decay = 42f; break; // сухой клик
            case 2: duration = 0.05f; tone = 320f; noise = 0.6f;  decay = 30f; break; // извлечение
            case 3: duration = 0.05f; tone = 260f; noise = 0.6f;  decay = 30f; break; // вставка
            default: duration = 0.08f; tone = 0f;   noise = 0.35f; decay = 18f; break; // доставание/убирание
        }

        int samples = Mathf.Max(1, (int)(sampleRate * duration));
        float[] data = new float[samples];

        float phase = 0f;
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / samples;
            float envelope = Mathf.Exp(-decay * t);
            float value = 0f;
            if (tone > 0f)
            {
                phase += 2f * Mathf.PI * tone / sampleRate;
                value += Mathf.Sin(phase) * 0.5f;
            }
            value += (Random.value * 2f - 1f) * noise;
            data[i] = value * envelope;
        }

        AudioClip clip = AudioClip.Create("Placeholder_" + kind, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
