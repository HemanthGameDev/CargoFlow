using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Optional conveyor art for a board, placed on the scene root next to the geometry it must line up with. A scene
    /// without this component, or without a prefab for a kind of piece, keeps the procedural belts for it. Visual data only.
    /// </summary>
    public sealed class ConveyorVisualSet : MonoBehaviour
    {
        [Tooltip("Straight belt tile whose deck renderer is named CF_BeltTop and which travels +X at zero yaw.")]
        [SerializeField] private GameObject straightBeltPrefab;

        [Tooltip("Optional 90 degree corner tile whose deck renderer is named CF_CornerBeltTop and which, at zero yaw, " +
                 "travels from its West edge to its North edge. Empty keeps procedural corners.")]
        [SerializeField] private GameObject cornerBeltPrefab;

        [Tooltip("Optional T-junction whose deck renderer is named CF_TJ_BeltDeck and which, at zero yaw, is entered from " +
                 "the South and leaves West or East. The corner prefab draws its chosen branch.")]
        [SerializeField] private GameObject tJunctionPrefab;

        [Tooltip("Optional cross-junction whose deck renderer is named CF_CJ_BeltDeck, with a material slot for each arm " +
                 "and one for the hub.")]
        [SerializeField] private GameObject crossJunctionPrefab;

        [Tooltip("Optional diverter with a DiverterVisual, whose deck renderer is named Conveyor_Belt and which, at zero " +
                 "yaw, is entered from the South and leaves West or East.")]
        [SerializeField] private GameObject diverterPrefab;

        [Tooltip("Optional merger with a MergerVisual, whose deck renderer is named Conveyor_Belt and which, at zero yaw, " +
                 "is entered from the West and the East and leaves South.")]
        [SerializeField] private GameObject mergerPrefab;

        [Tooltip("World height the top of the belt deck is mounted at. Parcels rest on 0.")]
        [SerializeField] private float deckWorldHeight = 0f;

        public GameObject StraightBeltPrefab => straightBeltPrefab;
        public GameObject CornerBeltPrefab => cornerBeltPrefab;
        public GameObject TJunctionPrefab => tJunctionPrefab;
        public GameObject CrossJunctionPrefab => crossJunctionPrefab;
        public GameObject DiverterPrefab => diverterPrefab;
        public GameObject MergerPrefab => mergerPrefab;
        public float DeckWorldHeight => deckWorldHeight;
    }
}
