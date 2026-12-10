using UnityEngine;

// Local-space offset for the VMC root offset GO (child of navigationRig).
// Values represent position (x, 0, z) and a yaw rotation (degrees) around Y.
public struct VmcRootOffset
{
    public float x;
    public float z;
    public float rotationY;

    public VmcRootOffset(float x, float z, float rotationY)
    {
        this.x = x;
        this.z = z;
        this.rotationY = rotationY;
    }

    public static VmcRootOffset Zero => new VmcRootOffset(0f, 0f, 0f);
}
