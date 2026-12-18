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
        private const float TitleRippleInterval = 2.8f;

        [SerializeField] private RippleEffectURP ripple;
        [SerializeField] private GameObject splashPrefab;
        [SerializeField, Min(.1f)] private float splashPlaybackSpeed = 2.4f;
        [SerializeField] private GameObject birdPrefab;

        private readonly ParticleSystem[] splashes = new ParticleSystem[SplashPoolSize];
        private readonly HashSet<FaceId> birdFaces = new();
        private readonly List<GameObject> birds = new();
        private int nextSplash;
        private Vector3 splashSize;
        private TowerAudio towerAudio;
        private GameObject titleBirds;
        private Camera titleCamera;
        private float titleRadius;
        private float titleRippleRemaining;
        private bool titleRippleOnRight;

        private void Awake() => towerAudio = GetComponentInParent<TowerAudio>();

        private void Start()
        {
            if (ripple) ripple.Init();
            if (!splashPrefab) return;

            for (int i = 0; i < splashes.Length; i++)
            {
                var instance = Instantiate(splashPrefab, transform);
                instance.transform.localScale *= SplashScale;
                splashSize = instance.transform.localScale;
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

        internal void PlayLandingSound() => towerAudio?.PlayGame(TowerAudioCue.BuildingPlace);

        public void Play(int cellId, Vector3 normal, float radius, bool heavy = false)
        {
            Vector3 tangent = Vector3.Cross(normal, Vector3.up);
            if (tangent.sqrMagnitude < .01f) tangent = Vector3.Cross(normal, Vector3.right);

            var splash = splashes[nextSplash];
            if (splash)
            {
                nextSplash = (nextSplash + 1) % splashes.Length;
                splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                splash.transform.localScale = splashSize * (heavy ? 1.35f : 1f);
                splash.transform.SetLocalPositionAndRotation(normal * radius, Quaternion.LookRotation(normal, tangent));
                splash.gameObject.SetActive(true);
                splash.Play(true);
            }

            if (birdPrefab && birdFaces.Add(Board.FaceOf(cellId)))
            {
                var bird = CreateBirds();
                bird.transform.SetLocalPositionAndRotation(normal * radius * 1.32f, Quaternion.LookRotation(tangent, normal));
                birds.Add(bird);
                towerAudio?.PlayGame(TowerAudioCue.BirdsTakeoff);
            }
        }

        private GameObject CreateBirds()
        {
            var bird = Instantiate(birdPrefab, transform);
            bird.transform.localScale *= BirdScale;
            foreach (var particles in bird.GetComponentsInChildren<ParticleSystem>())
            {
                var main = particles.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
            }
            return bird;
        }

        public void ShowTitle(Camera camera, float radius, bool emptySea = true)
        {
            if (!camera) return;
            // The full-screen rings would cross the buildings on the city menu.
            titleCamera = emptySea ? camera : null;
            titleRadius = radius;
            titleRippleRemaining = .25f;
            titleRippleOnRight = false;
            if (!birdPrefab || titleBirds) return;

            Vector3 right = transform.InverseTransformDirection(camera.transform.right);
            Vector3 up = transform.InverseTransformDirection(camera.transform.up);
            Vector3 towardCamera = transform.InverseTransformPoint(camera.transform.position).normalized;
            Vector3 flight = (right + towardCamera * .85f + up * .2f).normalized;
            titleBirds = CreateBirds();
            titleBirds.name = "Title Screen Birds";
            titleBirds.transform.localScale *= 1.35f;
            titleBirds.transform.SetLocalPositionAndRotation(
                (towardCamera * 1.18f - right * .55f + up * .19f) * radius,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(towardCamera, flight), flight));
        }

        private void Update()
        {
            if (titleCamera && ripple)
            {
                titleRippleRemaining -= Time.deltaTime;
                if (titleRippleRemaining <= 0f)
                {
                    var right = transform.InverseTransformDirection(titleCamera.transform.right);
                    var up = transform.InverseTransformDirection(titleCamera.transform.up);
                    var towardCamera = transform.InverseTransformPoint(titleCamera.transform.position).normalized;
                    var normal = (towardCamera + right * (titleRippleOnRight ? .43f : -.38f) -
                        up * (titleRippleOnRight ? .18f : .31f)).normalized;
                    ripple.ActivateRipple(transform.TransformPoint(normal * titleRadius), transform,
                        strength: .75f, speed: .44f, surfaceRings: true);
                    titleRippleOnRight = !titleRippleOnRight;
                    titleRippleRemaining = TitleRippleInterval;
                }
            }

            foreach (var splash in splashes)
            {
                if (splash && splash.gameObject.activeSelf && !splash.IsAlive(true))
                    splash.gameObject.SetActive(false);
            }
        }

        public void ResetEffects()
        {
            titleCamera = null;
            if (titleBirds)
            {
                titleBirds.SetActive(false);
                Destroy(titleBirds);
                titleBirds = null;
            }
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
