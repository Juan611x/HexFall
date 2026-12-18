using HexFall.World;
using UnityEngine;

namespace HexFall.Tutorial.Runtime
{
    // A scene object the tutorial shows or hides by id ("show:orbs"). Several objects may share an id.
    // An optional appear sound plays where the object stands each time it goes from hidden to shown.
    public sealed class TutorialGroup : MonoBehaviour
    {
        [SerializeField] private string groupId;
        [Tooltip("Played in 3D at this object when the tutorial shows it. Leave empty for a silent group.")]
        [SerializeField] private AudioClip appearClip;
        [Range(0f, 1f)] [SerializeField] private float appearVolume = 0.8f;

        public string GroupId => groupId;

        public void SetShown(bool shown)
        {
            var appearing = shown && !gameObject.activeSelf;
            gameObject.SetActive(shown);
            if (appearing) SpatialSfx.Play(appearClip, transform.position, appearVolume);
        }
    }
}
