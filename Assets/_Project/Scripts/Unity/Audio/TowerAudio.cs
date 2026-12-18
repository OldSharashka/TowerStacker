using System;
using UnityEngine;

namespace Tower.Unity.View
{
    internal enum TowerAudioCue
    {
        BuildingPickup, BuildingPlace, BuildingReturn, BuildingCancel, ScoreTick, ScoreBonus,
        Reroll, TurnTransition,
        // Slot 8 was RoundStart. Preserve the serialized IDs used by existing scenes.
        BirdsTakeoff = 9,
        ButtonClick, StartGame, SettingsOpen, SettingsClose, CardOffer, CardSelect, CardAcquire,
        CardReplace, CardBack, Restart, MenuMusic, GameMusic, Ocean, ResultWin, ResultFail
    }

    [DisallowMultipleComponent]
    public sealed class TowerAudio : MonoBehaviour
    {
        [Serializable]
        private struct Entry
        {
            public TowerAudioCue cue;
            public AudioClip clip;
        }

        private const string MusicKey = "TowerStacker.MusicVolume";
        private const string EffectsKey = "TowerStacker.EffectsVolume";
        private const float CrossfadeTime = .65f;

        [SerializeField] private Entry[] clips = Array.Empty<Entry>();
        private readonly AudioClip[] library = new AudioClip[(int)TowerAudioCue.ResultFail + 1];
        private readonly AudioSource[] music = new AudioSource[2];
        private AudioSource ocean;
        private AudioSource gameplay;
        private AudioSource ui;
        private AudioSource jingle;
        private int musicIndex;
        private float transition = 1f;
        private float nextScoreTime;
        private float nextBonusTime;
        private float musicDuck = 1f;

        internal float MusicVolume { get; private set; }
        internal float EffectsVolume { get; private set; }

        private void Awake()
        {
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, .8f));
            EffectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, .8f));
            foreach (var entry in clips)
            {
                if (!entry.clip) continue;
                library[(int)entry.cue] = entry.clip;
                if (entry.clip.loadType != AudioClipLoadType.Streaming &&
                    entry.clip.loadState == AudioDataLoadState.Unloaded)
                    entry.clip.LoadAudioData();
            }

            music[0] = CreateSource("Music A", true);
            music[1] = CreateSource("Music B", true);
            ocean = CreateSource("Ocean", true);
            gameplay = CreateSource("Game SFX");
            ui = CreateSource("UI SFX");
            jingle = CreateSource("Result Music");
            ApplyVolumes();
        }

        private AudioSource CreateSource(string label, bool loop = false)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = loop;
            return source;
        }

        internal void ShowTitle() => PlayBackground(TowerAudioCue.MenuMusic);

        internal void StartRun()
        {
            gameplay.Stop();
            jingle.Stop();
            nextScoreTime = nextBonusTime = 0f;
            PlayBackground(TowerAudioCue.GameMusic);
        }

        private void PlayBackground(TowerAudioCue cue)
        {
            if (!ocean.isPlaying)
            {
                ocean.clip = library[(int)TowerAudioCue.Ocean];
                if (ocean.clip) ocean.Play();
            }

            var clip = library[(int)cue];
            var current = music[musicIndex];
            if (!clip || (current.clip == clip && current.isPlaying)) return;

            if (current.isPlaying)
            {
                musicIndex = 1 - musicIndex;
                transition = 0f;
                current = music[musicIndex];
                current.Stop();
            }

            current.clip = clip;
            ApplyVolumes();
            current.Play();
        }

        internal void PlayGame(TowerAudioCue cue) => PlayOneShot(gameplay, cue);
        internal void PlayUi(TowerAudioCue cue) => PlayOneShot(ui, cue);

        private void PlayOneShot(AudioSource source, TowerAudioCue cue)
        {
            var clip = library[(int)cue];
            if (clip) source.PlayOneShot(clip);
        }

        // Each source owns one cue. Keep stacked ticks quieter than the next splash.
        internal void PlayContribution(bool bonus, float volume)
        {
            var clip = library[(int)(bonus ? TowerAudioCue.ScoreBonus : TowerAudioCue.ScoreTick)];
            if (clip) gameplay.PlayOneShot(clip, volume);
        }

        internal void PlayScore(bool bonus)
        {
            var now = Time.unscaledTime;
            if (bonus)
            {
                if (now < nextBonusTime) return;
                PlayGame(TowerAudioCue.ScoreBonus);
                nextBonusTime = now + .13f;
            }
            else
            {
                if (now < nextScoreTime) return;
                PlayGame(TowerAudioCue.ScoreTick);
            }

            nextScoreTime = now + .10f;
        }

        internal void PlayResult(bool success)
        {
            jingle.clip = library[(int)(success ? TowerAudioCue.ResultWin : TowerAudioCue.ResultFail)];
            if (jingle.clip) jingle.Play();
        }

        internal void PauseGameplay(bool paused)
        {
            if (paused) gameplay.Pause();
            else gameplay.UnPause();
        }

        internal void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicKey, MusicVolume);
            ApplyVolumes();
        }

        internal void SetEffectsVolume(float value)
        {
            EffectsVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(EffectsKey, EffectsVolume);
            ApplyVolumes();
        }

        private void Update()
        {
            float fade = Mathf.MoveTowards(transition, 1f, Time.unscaledDeltaTime / CrossfadeTime);
            float duck = Mathf.MoveTowards(musicDuck, jingle.isPlaying ? .32f : 1f, Time.unscaledDeltaTime * 5f);
            if (fade == transition && duck == musicDuck) return;

            transition = fade;
            musicDuck = duck;
            if (transition >= 1f && music[1 - musicIndex].isPlaying)
                music[1 - musicIndex].Stop();
            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            float musicGain = MusicVolume * musicDuck * .75f;
            music[musicIndex].volume = musicGain * transition;
            music[1 - musicIndex].volume = musicGain * (1f - transition);
            jingle.volume = MusicVolume * .9f;
            ocean.volume = EffectsVolume * .48f;
            gameplay.volume = EffectsVolume;
            ui.volume = EffectsVolume * .9f;
        }

        private void OnApplicationQuit() => PlayerPrefs.Save();
    }
}
