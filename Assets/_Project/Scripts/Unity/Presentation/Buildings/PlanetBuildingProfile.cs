using UnityEngine;

namespace Tower.Unity.View
{
    public sealed class PlanetBuildingProfile : ScriptableObject
    {
        public TextAsset ModuleMap;
        public GameObject[] ModulePrefabs;
        public Material[] TypeMaterials;
        public Sprite[] TypeIcons;
        public Material SeamMaterial;
        public GameObject WindowLight;
    }
}
