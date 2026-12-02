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

        public static readonly (string child, string parent)[] Tentacle =
        {
            ("Seg_1", "Seg_0"),
            ("Seg_2", "Seg_1"),
            ("Seg_3", "Seg_2"),
            ("Seg_4", "Seg_3"),
            ("Seg_5", "Seg_4"),
            ("Eye", "Seg_4")
        };

        public static readonly (string child, string parent)[] Parasite =
        {
            ("Trunk", "Root"),
            ("Head", "Trunk"),
            ("Jaw", "Head"),
            ("Eye_C", "Head"),
            ("Eye_0", "Head"),
            ("Eye_1", "Head"),
            ("Eye_2", "Head"),
            ("Eye_3", "Head"),
            ("Eye_4", "Head"),
            ("Eye_5", "Head"),
            ("Eye_6", "Head"),
            ("Eye_7", "Head"),
            ("Socket_0", "Trunk"),
            ("Socket_1", "Trunk"),
            ("Socket_2", "Trunk"),
            ("Socket_3", "Trunk")
        };

        public static readonly (string child, string parent)[] Lodger =
        {
            ("Leg_L0", "Body"),
            ("Leg_L1", "Body"),
            ("Leg_L2", "Body"),
            ("Leg_R0", "Body"),
            ("Leg_R1", "Body"),
            ("Leg_R2", "Body"),
            ("Front", "Body")
        };

        public static readonly (string child, string parent)[] Rider =
        {
            ("Head", "Body"),
            ("Arm_L", "Body"),
            ("Arm_R", "Body"),
            ("Lantern", "Arm_R")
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
