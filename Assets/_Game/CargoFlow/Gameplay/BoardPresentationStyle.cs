using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Optional settings for a board shown as one continuous factory floor, placed on the scene root. Without it the
    /// greybox presentation is unchanged. It only changes what is drawn and the height taps are measured at; the logical
    /// grid and the plan are the same.
    /// </summary>
    public sealed class BoardPresentationStyle : MonoBehaviour
    {
        [Tooltip("World height of the floor surface belts are placed on. Taps are measured on this plane.")]
        [SerializeField] private float floorHeight = -0.04f;
        [Tooltip("Placement markers on cells that can take a belt.")]
        [SerializeField] private Material markerMaterial;
        [Tooltip("Marker under the pointer on a cell that cannot take a belt.")]
        [SerializeField] private Material blockedMaterial;
        [Tooltip("See-through material of the previewed piece where it can be placed. Its colour is the tint and opacity.")]
        [SerializeField] private Material ghostMaterial;
        [Tooltip("The same where it cannot.")]
        [SerializeField] private Material ghostBlockedMaterial;
        [Tooltip("Brackets around the placed piece being edited; its colour also tints that piece.")]
        [SerializeField] private Material selectionMaterial;

        public float FloorHeight => floorHeight;
        public Material MarkerMaterial => markerMaterial;
        public Material BlockedMaterial => blockedMaterial;
        public Material GhostMaterial => ghostMaterial;
        public Material GhostBlockedMaterial => ghostBlockedMaterial;
        public Material SelectionMaterial => selectionMaterial;
    }
}
