public static class MotionControlNames
{
    public const string Head = "Head";
    public const string LeftHand = "LeftHand";
    public const string RightHand = "RightHand";
    public const string ViveTrackerPrefix = "ViveTracker";
    public const string VmcTrackerPrefix = "VmcTracker";
    public const string VmcRoot = "Root";

    public static readonly string[] VmcBones =
    {
        "Hips",
        "LeftUpperLeg",
        "RightUpperLeg",
        "LeftLowerLeg",
        "RightLowerLeg",
        "LeftFoot",
        "RightFoot",
        "Spine",
        "Chest",
        "UpperChest",
        "Neck",
        "LeftShoulder",
        "RightShoulder",
        "LeftUpperArm",
        "RightUpperArm",
        "LeftLowerArm",
        "RightLowerArm",
    };

    public static bool IsHeadOrHands(string name)
    {
        return name == Head || IsHands(name);
    }

    public static bool IsHands(string name)
    {
        return name == LeftHand || name == RightHand;
    }

    public static bool IsViveTracker(string name)
    {
        return name.StartsWith(ViveTrackerPrefix);
    }

    public static bool IsVmcTracker(string name)
    {
        return name.StartsWith(VmcTrackerPrefix);
    }
}
