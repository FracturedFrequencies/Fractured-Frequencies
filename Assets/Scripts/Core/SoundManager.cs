using UnityEngine;

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [SerializeField] private AudioSource soundObject;

    void Awake()
    {
        Instance = this;
    }

    public void PlaySound(AudioClip clip, Transform origin, float volume = 1f, float pitch = 1f)
    {
        PlaySound(clip, origin, volume, pitch, pitch);
    }

    public void PlaySound(AudioClip clip, Transform origin, float volume, float minPitch, float maxPitch)
    {
        AudioSource audioSource = Instantiate(soundObject, origin.position, Quaternion.identity);
        audioSource.spatialBlend = 1f;
        audioSource.clip = clip;
        audioSource.volume = volume;
        audioSource.pitch = Random.Range(minPitch, maxPitch);
        audioSource.Play();
        Destroy(audioSource.gameObject, audioSource.clip.length);
    }

    public void PlaySoundRandom(AudioClip[] clip, Transform origin, float volume = 1f, float minPitch = 1f, float maxPitch = 1f)
    {
        int random = Random.Range(0, clip.Length);
        AudioSource audioSource = Instantiate(soundObject, origin.position, Quaternion.identity);
        audioSource.spatialBlend = 1f;
        audioSource.clip = clip[random];
        audioSource.volume = volume;
        audioSource.pitch = Random.Range(minPitch, maxPitch);
        audioSource.Play();
        Destroy(audioSource.gameObject, audioSource.clip.length);
    }
}
