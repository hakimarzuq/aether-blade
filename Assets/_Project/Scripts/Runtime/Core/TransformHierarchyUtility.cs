using UnityEngine;

namespace AetherBlade.Core
{
    /// <summary>
    /// Shared zero-allocation Transform hierarchy traversal helpers used across runtime and editor modules.
    /// </summary>
    public static class TransformHierarchyUtility
    {
        /// <summary>
        /// Performs a depth-first search for the first Transform matching <paramref name="targetName"/>
        /// starting at <paramref name="root"/> (inclusive).
        /// </summary>
        public static Transform FindDeepChild(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName))
            {
                return null;
            }

            if (root.name == targetName)
            {
                return root;
            }

            int childCount = root.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform hit = FindDeepChild(root.GetChild(i), targetName);
                if (hit != null)
                {
                    return hit;
                }
            }

            return null;
        }
    }
}
