// Parent lookup for the VMC (Unity HumanBodyBones) bone hierarchy.
// Keys and values are bone names as sent by the VMC sender (case-insensitive).
// A null/absent parent means the bone hangs off the root.
public static class VmcHierarchy
{
    private static readonly System.Collections.Generic.Dictionary<string, string> Parents = new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
    {
        { "Hips", null },
        { "Spine", "Hips" },
        { "Chest", "Spine" },
        { "UpperChest", "Chest" },
        { "Neck", "UpperChest" },
        { "Head", "Neck" },
        { "LeftEye", "Head" },
        { "RightEye", "Head" },
        { "LeftShoulder", "UpperChest" },
        { "RightShoulder", "UpperChest" },
        { "LeftUpperArm", "LeftShoulder" },
        { "RightUpperArm", "RightShoulder" },
        { "LeftLowerArm", "LeftUpperArm" },
        { "RightLowerArm", "RightUpperArm" },
        { "LeftHand", "LeftLowerArm" },
        { "RightHand", "RightLowerArm" },
        { "LeftUpperLeg", "Hips" },
        { "RightUpperLeg", "Hips" },
        { "LeftLowerLeg", "LeftUpperLeg" },
        { "RightLowerLeg", "RightUpperLeg" },
        { "LeftFoot", "LeftLowerLeg" },
        { "RightFoot", "RightLowerLeg" },
        { "LeftToes", "LeftFoot" },
        { "RightToes", "RightFoot" },
    };

    public static string GetParent(string boneName)
    {
        string parent;
        if (Parents.TryGetValue(boneName, out parent))
            return parent;
        return null;
    }
}
