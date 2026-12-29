using System;
using System.Collections.Generic;
using UnityEngine;

namespace DMS5.Tho
{
    [Serializable]
    public sealed class ThoPoseTemplate
    {
        public string id;
        public string poseName;
        public Vector2[] landmarks = new Vector2[33];
        public int[] requiredIndices = { 11, 12, 13, 14, 15, 16, 23, 24, 25, 26, 27, 28 };
        public float[] jointWeights = new float[33];
        [Range(0.05f, 1.5f)] public float accuracyTolerance = 0.55f;
        public Sprite customReferenceSprite;

        public ThoPoseTemplate()
        {
            for (int i = 0; i < jointWeights.Length; i++) jointWeights[i] = 1f;
        }
    }

    [CreateAssetMenu(menuName = "Thọ/Pose Catalog")]
    public sealed class ThoPoseCatalog : ScriptableObject
    {
        public List<ThoPoseTemplate> poses = new List<ThoPoseTemplate>();
    }
}
