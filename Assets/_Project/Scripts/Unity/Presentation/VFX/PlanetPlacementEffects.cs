using System.Collections.Generic;
using Tower.Core;
using UnityEngine;

namespace Tower.Unity.View
{
    public sealed class PlanetPlacementEffects : MonoBehaviour
    {
        [SerializeField] private RippleEffectURP ripple;
        [SerializeField] private GameObject splashPrefab;
        [SerializeField] private GameObject birdPrefab;
        private readonly HashSet<FaceId> birdFaces = new();

        public void Play(int cellId, Vector3 normal, float radius)
        {
            if (ripple) ripple.ActivateRipple(transform.TransformPoint(normal * radius));
            if (splashPrefab) Spawn(splashPrefab,normal,radius,5f,true);
            if (birdPrefab && birdFaces.Add(Board.FaceOf(cellId)))
                Spawn(birdPrefab,normal,radius*1.32f,0f,false);
        }

        public void ResetEffects()
        {
            birdFaces.Clear();
            if (ripple) ripple.ClearRipple();
            foreach (Transform child in transform)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        private void Spawn(GameObject prefab,Vector3 normal,float radius,float lifetime,bool splash)
        {
            var instance = Instantiate(prefab,transform);
            instance.transform.localPosition = normal*radius;
            var tangent = Vector3.Cross(normal,Vector3.up);
            if (tangent.sqrMagnitude < .01f) tangent = Vector3.Cross(normal,Vector3.right);
            instance.transform.localRotation = splash
                ? Quaternion.LookRotation(normal,tangent)
                : Quaternion.LookRotation(tangent,normal);
            instance.transform.localScale *= .05f;
            foreach (var particles in instance.GetComponentsInChildren<ParticleSystem>())
            {
                var main = particles.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                if (splash) main.loop = false;
            }
            if (lifetime > 0) Destroy(instance,lifetime);
        }
    }
}
