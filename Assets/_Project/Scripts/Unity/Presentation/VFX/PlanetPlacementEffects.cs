using System.Collections.Generic;
using Tower.Core;
using UnityEngine;

namespace Tower.Unity.View
{
    public sealed class PlanetPlacementEffects : MonoBehaviour
    {
        private const int SplashPoolSize = 3;
        private const float SplashScale = .05f;
        private const float BirdScale = .05f;

        [SerializeField] private RippleEffectURP ripple;
        [SerializeField] private GameObject splashPrefab;
        [SerializeField, Min(.1f)] private float splashPlaybackSpeed = 2.4f;
        [SerializeField] private GameObject birdPrefab;

        private readonly ParticleSystem[] splashes = new ParticleSystem[SplashPoolSize];
        private readonly HashSet<FaceId> birdFaces = new();
        private readonly List<GameObject> birds = new();
        private int nextSplash;
        private TowerAudio audio;

        private void Awake() => audio = GetComponentInParent<TowerAudio>();

        private void Start()
        {
            if (ripple) ripple.Init();
            if (!splashPrefab) return;

            for (int i = 0; i < splashes.Length; i++)
            {
                var instance = Instantiate(splashPrefab, transform);
                instance.transform.localScale *= SplashScale;
                var root = instance.GetComponent<ParticleSystem>();
                root.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                foreach (var particles in instance.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = particles.main;
                    main.playOnAwake = false;
                    main.loop = false;
                    main.duration = Mathf.Min(main.duration, 1f);
                    main.simulationSpeed *= splashPlaybackSpeed;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                }
                instance.SetActive(false);
                splashes[i] = root;
            }
        }

        public void Play(int cellId, Vector3 normal, float radius)
        {
            if (ripple) ripple.ActivateRipple(transform.TransformPoint(normal * radius), transform);

            Vector3 tangent = Vector3.Cross(normal, Vector3.up);
            if (tangent.sqrMagnitude < .01f) tangent = Vector3.Cross(normal, Vector3.right);

            var splash = splashes[nextSplash];
            if (splash)
            {
                nextSplash = (nextSplash + 1) % splashes.Length;
                splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                splash.transform.SetLocalPositionAndRotation(normal * radius, Quaternion.LookRotation(normal, tangent));
                splash.gameObject.SetActive(true);
                splash.Play(true);
            }

            if (birdPrefab && birdFaces.Add(Board.FaceOf(cellId)))
            {
                var bird = Instantiate(birdPrefab, transform);
                bird.transform.SetLocalPositionAndRotation(normal * radius * 1.32f, Quaternion.LookRotation(tangent, normal));
                bird.transform.localScale *= BirdScale;
                foreach (var particles in bird.GetComponentsInChildren<ParticleSystem>())
                {
                    var main = particles.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                }
                birds.Add(bird);
                audio?.PlayGame(TowerAudioCue.BirdsTakeoff);
            }
        }

        private void Update()
        {
            foreach (var splash in splashes)
            {
                if (splash && splash.gameObject.activeSelf && !splash.IsAlive(true))
                    splash.gameObject.SetActive(false);
            }
        }

        public void ResetEffects()
        {
            if (ripple) ripple.ClearRipple();
            nextSplash = 0;
            foreach (var splash in splashes)
            {
                if (!splash || !splash.gameObject.activeSelf) continue;
                splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                splash.gameObject.SetActive(false);
            }

            birdFaces.Clear();
            foreach (var bird in birds)
            {
                bird.SetActive(false);
                Destroy(bird);
            }
            birds.Clear();
        }
    }
}
