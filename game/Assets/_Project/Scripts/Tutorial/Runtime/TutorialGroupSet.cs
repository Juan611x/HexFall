using System;
using System.Collections.Generic;

namespace HexFall.Tutorial.Runtime
{
    // The tutorial groups of a scene, shown or hidden by id.
    public sealed class TutorialGroupSet
    {
        private readonly List<TutorialGroup> _groups;

        public TutorialGroupSet(IEnumerable<TutorialGroup> groups)
        {
            if (groups == null) throw new ArgumentNullException(nameof(groups));
            _groups = new List<TutorialGroup>(groups);
        }

        // True when at least one group has that id.
        public bool SetShown(string groupId, bool shown)
        {
            var found = false;
            foreach (var group in _groups)
            {
                if (group == null || group.GroupId != groupId) continue;
                group.SetShown(shown);
                found = true;
            }

            return found;
        }

        public void HideAll()
        {
            foreach (var group in _groups)
                if (group != null) group.SetShown(false);
        }
    }
}
