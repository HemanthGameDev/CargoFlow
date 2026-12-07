using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Optional, on the scene root: which level Plan Mode loads onto this scene. A scene without it plays Level 01. The
    /// level itself is data in code; the scene only has to put its machines where that data says they are.
    /// </summary>
    public sealed class LevelSelection : MonoBehaviour
    {
        [SerializeField] private LevelId level = LevelId.Level01;

        public LevelId Level => level;
    }
}
