using UnityEngine;

namespace Trapped.Gameplay
{
    [CreateAssetMenu(menuName = "Trapped/Photo Print Data", fileName = "PhotoPrintData")]
    public class PhotoPrintData : ScriptableObject
    {
        public string printId = "P0";
        public string displayTitle = "Entrance Gate";
        public string targetStageId = "A0";
        public bool isRequired = true;
        public bool isDecoy = false;
        public Texture2D printTexture;
        public float aspectRatio = 4f / 3f;
        public Vector2[] landmarkUVs;
        public string decoyMismatchClue = "";
    }
}
