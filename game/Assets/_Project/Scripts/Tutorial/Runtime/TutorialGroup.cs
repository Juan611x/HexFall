using UnityEngine;

namespace HexFall.Tutorial.Runtime
{
    // A scene object the tutorial shows or hides by id ("show:orbs"). Several objects may share an id.
    public sealed class TutorialGroup : MonoBehaviour
    {
        [SerializeField] private string groupId;

        public string GroupId => groupId;

        public void SetShown(bool shown) => gameObject.SetActive(shown);
    }
}
