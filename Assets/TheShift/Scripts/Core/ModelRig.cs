using UnityEngine;

namespace TheShift
{
    /// <summary>
    /// The Blender models arrive as flat lists of parts, each with its origin at its joint (the FBX exporter
    /// breaks nested objects). This rebuilds the joint chains so parts can be animated around their pivots.
    /// </summary>
    public static class ModelRig
    {
        public static readonly (string child, string parent)[] Whale =
        {
            ("Body_Mid", "Body_Front"),
            ("Tail_A", "Body_Mid"),
            ("Tail_B", "Tail_A"),
            ("Flukes", "Tail_B"),
            ("Fin_L", "Body_Front"),
            ("Fin_R", "Body_Front")
        };

        public static readonly (string child, string parent)[] Tuft =
        {
            ("Ears", "Body")
        };

        public static void Rebuild(Transform root, (string child, string parent)[] chain)
        {
            foreach (var (childName, parentName) in chain)
            {
                Transform child = Find(root, childName);
                Transform parent = Find(root, parentName);
                if (child != null && parent != null && child.parent != parent)
                {
                    child.SetParent(parent, true);
                }
            }
        }

        public static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name || t.name.StartsWith(name + "."))
                {
                    return t;
                }
            }
            return null;
        }
    }
}
