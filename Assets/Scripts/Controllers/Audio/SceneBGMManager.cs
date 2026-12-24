using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneBGMManager : MonoBehaviour
{
    public static PersistentBGMPlayer Instance => PersistentBGMPlayer.Instance;

    [System.Serializable]
    public struct SceneMusicEntry
    {
        public string sceneName;
        public AudioClip clip;
    }

    [Header("Audio Source (Optional - ưu tiên tự tạo BGM_Host)")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
    [SerializeField] private float fadeDuration = 0.6f;

    [Header("Scene Music Mapping")]
    [SerializeField] private List<SceneMusicEntry> sceneMusicList = new();

    [Header("Boss Override (Map 3)")]
    [SerializeField] private AudioClip bossClip;

    private void Awake()
    {
        AudioSource templateSource = bgmSource != null ? bgmSource : GetComponent<AudioSource>();

        if (PersistentBGMPlayer.Instance != null)
        {
            if (templateSource != null && templateSource != PersistentBGMPlayer.Instance.Source)
                templateSource.enabled = false;
            return;
        }

        GameObject hostObj = new GameObject("BGM_Host");
        DontDestroyOnLoad(hostObj);

        AudioSource persistentSource = hostObj.AddComponent<AudioSource>();
        if (templateSource != null)
        {
            persistentSource.outputAudioMixerGroup = templateSource.outputAudioMixerGroup;
            persistentSource.mute = templateSource.mute;
            persistentSource.priority = templateSource.priority;
            templateSource.enabled = false;
        }

        persistentSource.loop = true;
        persistentSource.playOnAwake = false;
        persistentSource.spatialBlend = 0f;
        persistentSource.volume = 0f;

        PersistentBGMPlayer player = hostObj.AddComponent<PersistentBGMPlayer>();
        player.Initialize(persistentSource, volume, fadeDuration, sceneMusicList, bossClip);
    }

    private void Start()
    {
        if (PersistentBGMPlayer.Instance != null)
            PersistentBGMPlayer.Instance.PlayMusicForScene(SceneManager.GetActiveScene().name);
    }

    public sealed class PersistentBGMPlayer : MonoBehaviour
    {
        public static PersistentBGMPlayer Instance { get; private set; }

        public AudioSource Source { get; private set; }

        private Dictionary<string, AudioClip> musicMap;
        private AudioClip bossClip;
        private AudioClip currentClip;
        private float volume = 0.6f;
        private float fadeDuration = 0.6f;
        private Coroutine fadeRoutine;

        public void Initialize(
            AudioSource source,
            float vol,
            float fade,
            List<SceneMusicEntry> entries,
            AudioClip boss)
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Source = source;
            volume = vol;
            fadeDuration = fade;
            bossClip = boss;

            musicMap = new Dictionary<string, AudioClip>();
            if (entries != null)
            {
                foreach (var entry in entries)
                {
                    string key = entry.sceneName?.Trim();
                    if (!string.IsNullOrEmpty(key) && entry.clip != null)
                        musicMap[key] = entry.clip;
                }
            }
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            PlayMusicForScene(scene.name);
        }

        public void PlayMusicForScene(string sceneName)
        {
            string key = sceneName?.Trim();
            if (string.IsNullOrEmpty(key) || musicMap == null) return;

            if (musicMap.TryGetValue(key, out AudioClip targetClip))
            {
                PlayClip(targetClip);
            }
            else
            {
                Debug.LogWarning($"[SceneBGMManager] Chưa map nhạc cho scene: '{key}'");
            }
        }

        public void PlayBossMusic()
        {
            if (bossClip != null)
                PlayClip(bossClip);
        }

        public void StopMusic()
        {
            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }

            currentClip = null;
            if (Source != null)
            {
                Source.Stop();
                Source.clip = null;
            }
        }

        public void PlayClip(AudioClip newClip)
        {
            if (newClip == null || Source == null) return;
            if (newClip == currentClip && Source.isPlaying) return;

            currentClip = newClip;
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeToClip(newClip));
        }

        private IEnumerator FadeToClip(AudioClip newClip)
        {
            float half = Mathf.Max(0.05f, fadeDuration * 0.5f);
            float startVol = Source.isPlaying ? Source.volume : 0f;

            for (float t = 0; t < half; t += Time.unscaledDeltaTime)
            {
                Source.volume = Mathf.Lerp(startVol, 0f, t / half);
                yield return null;
            }

            Source.clip = newClip;
            Source.Play();

            for (float t = 0; t < half; t += Time.unscaledDeltaTime)
            {
                Source.volume = Mathf.Lerp(0f, volume, t / half);
                yield return null;
            }

            Source.volume = volume;
            fadeRoutine = null;
        }
    }
}