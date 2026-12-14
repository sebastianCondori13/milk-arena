using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Música del lobby (Resources/Musica/Lobby): en bucle mientras el menú está abierto, con fundido al entrar a una partida
    /// y al volver. Usa el volumen general del juego (AudioListener) y un poco más bajo para no tapar los clics.
    /// </summary>
    public static class MilkMusic
    {
        const float Volume = 0.32f;
        const float FadeSeconds = 1.2f;
        static AudioSource source;
        static bool missing;

        public static void Tick(bool inMenu, bool story = false)
        {
            if (missing) return;
            if (source == null)
            {
                var clip = Resources.Load<AudioClip>("Musica/Lobby");
                if (clip == null) { missing = true; return; }
                var go = new GameObject("Música");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.clip = clip;
                source.loop = true;
                source.spatialBlend = 0f;
                source.playOnAwake = false;
                source.volume = 0f;
                source.ignoreListenerPause = true;
            }
            float target = inMenu ? (story ? .095f : Volume) : 0f;
            source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * Volume / FadeSeconds);
            if (inMenu && !source.isPlaying) source.Play();
            if (!inMenu && source.isPlaying && source.volume <= 0.001f) source.Pause();
        }
    }
}
