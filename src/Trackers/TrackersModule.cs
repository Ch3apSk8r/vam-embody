using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using SimpleJSON;
using UnityEngine;

public interface ITrackersModule : IEmbodyModule
{
    JSONStorableBool useProfileJSON { get; }
    JSONStorableBool restorePoseAfterPossessJSON { get; }
    JSONStorableBool previewTrackerOffsetJSON { get; }
    JSONStorableBool useVMCJSON { get; }
    List<MotionControllerWithCustomPossessPoint> motionControls { get; }
    IEnumerable<MotionControllerWithCustomPossessPoint> viveTrackers { get; }
    IEnumerable<MotionControllerWithCustomPossessPoint> headAndHands { get; }
    MotionControllerWithCustomPossessPoint headMotionControl { get; }
    MotionControllerWithCustomPossessPoint leftHandMotionControl { get; }
    MotionControllerWithCustomPossessPoint rightHandMotionControl { get; }
    List<FreeControllerV3WithSnapshot> controllers { get; }
    void BindFingers();
    void ReleaseFingers();
    void ClearPersonalData();
    void RefreshHands();
}

public class TrackersModule : EmbodyModuleBase, ITrackersModule
{
    public const string Label = "Trackers";

    public override string storeId => "Trackers";
    public override string label => Label;

    public List<MotionControllerWithCustomPossessPoint> motionControls { get; } = new List<MotionControllerWithCustomPossessPoint>();
    public MotionControllerWithCustomPossessPoint headMotionControl { get; private set; }
    public MotionControllerWithCustomPossessPoint leftHandMotionControl { get; private set; }
    public MotionControllerWithCustomPossessPoint rightHandMotionControl { get; private set; }

    public IEnumerable<MotionControllerWithCustomPossessPoint> viveTrackers => motionControls
        .Where(t => MotionControlNames.IsViveTracker(t.name));

    public IEnumerable<MotionControllerWithCustomPossessPoint> headAndHands => motionControls
        .Where(t => MotionControlNames.IsHeadOrHands(t.name));

    public List<FreeControllerV3WithSnapshot> controllers { get; } = new List<FreeControllerV3WithSnapshot>();
    public VmcReceiverSource vmcReceiver { get; private set; }
    public JSONStorableBool useVMCJSON { get; } = new JSONStorableBool("UseVMC", false);
    public MotionControllerWithCustomPossessPoint rootMotionControl { get; private set; }
    public List<MotionControllerWithCustomPossessPoint> vmcBoneMotionControls { get; } = new List<MotionControllerWithCustomPossessPoint>();

    private GameObject _vmcRootGO;
    private GameObject _vmcRootOffsetGO;
    private readonly Dictionary<string, GameObject> _vmcBoneGOs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
    private bool _vmcAlignmentPending;
    private VmcRootOffset _vmcRootOffset = VmcRootOffset.Zero;
    public JSONStorableBool useProfileJSON { get; } = new JSONStorableBool("ImportDefaultsOnLoad", true);
    public JSONStorableBool restorePoseAfterPossessJSON { get; } = new JSONStorableBool("RestorePoseAfterPossess", true);
    public JSONStorableBool previewTrackerOffsetJSON { get; } = new JSONStorableBool("PreviewTrackerOffset", false);

    private FreeControllerV3WithSnapshot _leftHandController;
    private FreeControllerV3WithSnapshot _rightHandController;

    public override void InitStorables()
    {
        base.InitStorables();
        selectedJSON.defaultVal = true;
        selectedJSON.valNoCallback = selectedJSON.defaultVal;

        headMotionControl = AddMotionControl(
            MotionControlNames.Head,
            () => context.head,
            VamConstants.HeadControlName
        );
        leftHandMotionControl = AddMotionControl(
            MotionControlNames.LeftHand,
            () => context.LeftHand(leftHandMotionControl?.useLeapPositioning ?? false),
            VamConstants.LeftHandControlName,
            mc => HandsAdjustments.ConfigureHand(mc, false)
        );
        rightHandMotionControl = AddMotionControl(
            MotionControlNames.RightHand,
            () => context.RightHand(rightHandMotionControl?.useLeapPositioning ?? false),
            VamConstants.RightHandControlName,
            mc => HandsAdjustments.ConfigureHand(mc, true)
        );
        AddMotionControl($"{MotionControlNames.ViveTrackerPrefix}1", () => context.viveTracker1 != null && context.viveTracker1.gameObject.activeInHierarchy ? context.viveTracker1 : null);
        AddMotionControl($"{MotionControlNames.ViveTrackerPrefix}2", () => context.viveTracker2 != null && context.viveTracker2.gameObject.activeInHierarchy ? context.viveTracker2 : null);
        AddMotionControl($"{MotionControlNames.ViveTrackerPrefix}3", () => context.viveTracker3 != null && context.viveTracker3.gameObject.activeInHierarchy ? context.viveTracker3 : null);
        AddMotionControl($"{MotionControlNames.ViveTrackerPrefix}4", () => context.viveTracker4 != null && context.viveTracker4.gameObject.activeInHierarchy ? context.viveTracker4 : null);
        AddMotionControl($"{MotionControlNames.ViveTrackerPrefix}5", () => context.viveTracker5 != null && context.viveTracker5.gameObject.activeInHierarchy ? context.viveTracker5 : null);
        AddMotionControl($"{MotionControlNames.ViveTrackerPrefix}6", () => context.viveTracker6 != null && context.viveTracker6.gameObject.activeInHierarchy ? context.viveTracker6 : null);
        AddMotionControl($"{MotionControlNames.ViveTrackerPrefix}7", () => context.viveTracker7 != null && context.viveTracker7.gameObject.activeInHierarchy ? context.viveTracker7 : null);
        AddMotionControl($"{MotionControlNames.ViveTrackerPrefix}8", () => context.viveTracker8 != null && context.viveTracker8.gameObject.activeInHierarchy ? context.viveTracker8 : null);

        rootMotionControl = AddMotionControl($"{MotionControlNames.VmcTrackerPrefix}{MotionControlNames.VmcRoot}", () => vmcReceiver != null && vmcReceiver.RootTransform != null ? vmcReceiver.RootTransform : null);
        rootMotionControl.enabled = false;

        foreach (var boneName in MotionControlNames.VmcBones)
        {
            var mc = AddMotionControl($"{MotionControlNames.VmcTrackerPrefix}{boneName}", () => GetVmcBoneTransform(boneName));
            mc.enabled = false;
            vmcBoneMotionControls.Add(mc);
        }

        useVMCJSON.setCallbackFunction = val =>
        {
            if (val) StartVmcReceiver();
            else StopVmcReceiver();
            if (enabled) TryBindTrackers();
            // TODO2: Update list of all trackers so we don't have to close and reopen the panel
        };

        previewTrackerOffsetJSON.setCallbackFunction = val =>
        {
            foreach (var mc in motionControls)
            {
                mc.SyncMotionControl();
                if (!val || mc.name != MotionControlNames.Head || mc.currentMotionControl != null && mc.currentMotionControl == context.diagnostics.head)
                {
                    mc.showPreview = val;
                }
            }
        };
    }

    public override void InitReferences()
    {
        base.InitReferences();

        foreach (var motionControl in motionControls)
        {
            motionControl.SyncMotionControl();
        }

        foreach (var controller in context.containingAtom.freeControllers.Where(fc => fc.name.EndsWith(VamConstants.ControlSuffix)))
        {
            var controllerWithSnapshot = new FreeControllerV3WithSnapshot(controller);
            controllers.Add(controllerWithSnapshot);
            switch (controller.name)
            {
                case VamConstants.LeftHandControlName:
                    _leftHandController = controllerWithSnapshot;
                    break;
                case VamConstants.RightHandControlName:
                    _rightHandController = controllerWithSnapshot;
                    break;
            }
        }
    }

    private Transform GetVmcBoneTransform(string boneName)
    {
        if (vmcReceiver == null) return null;
        GameObject go;
        if (!_vmcBoneGOs.TryGetValue(boneName, out go) || go == null) return null;
        return go.transform;
    }

    private MotionControllerWithCustomPossessPoint AddMotionControl(string motionControlName, Func<Transform> getMotionControl, string mappedControllerName = null, Action<MotionControllerWithCustomPossessPoint> configure = null)
    {
        var motionControl = MotionControllerWithCustomPossessPoint.Create(motionControlName, getMotionControl, configure);
        motionControl.mappedControllerName = mappedControllerName;
        motionControl.defaultControllerName = mappedControllerName;
        motionControls.Add(motionControl);
        return motionControl;
    }

    private void AdjustHeadToEyesOffset()
    {
        var eyes = containingAtom.GetComponentsInChildren<LookAtWithLimits>();
        var eyesCenter = (eyes.First(eye => eye.name == VamConstants.LeftEyeBoneName).transform.localPosition + eyes.First(eye => eye.name == VamConstants.RightEyeBoneName).transform.localPosition) / 2f;
        headMotionControl.offsetControllerBase = -eyesCenter;
    }

        private void ApplyVmcRootOffset()
    {
        if (_vmcRootOffsetGO == null) return;
        _vmcRootOffsetGO.transform.localPosition = new Vector3(_vmcRootOffset.x, 0f, _vmcRootOffset.z);
        _vmcRootOffsetGO.transform.localRotation = Quaternion.Euler(0f, _vmcRootOffset.rotationY, 0f);
    }

    // Align the VMC root so the neck bone meets the head (the head is the source of truth and lives in the navigation rig).
    private void AlignVmcRootWithHead()
    {
        if (vmcReceiver == null || _vmcRootGO == null || _vmcRootOffsetGO == null) return;
        var neckTransform = GetVmcBoneTransform("Neck");
        if (neckTransform == null) return;
        var headTransform = context.head;
        if (headTransform == null) return;

        var rig = SuperController.singleton.navigationRig;

        // Zero the offset so the neck pose reflects only the receiver's pose + rig.
        _vmcRootOffsetGO.transform.localPosition = Vector3.zero;
        _vmcRootOffsetGO.transform.localRotation = Quaternion.identity;

        // Yaw-only delta. World-space yaw is fine: the rig's own yaw cancels out when comparing
        // two transforms in the same rig.
        _vmcRootOffset.rotationY = Mathf.DeltaAngle(neckTransform.rotation.eulerAngles.y, headTransform.rotation.eulerAngles.y);
        ApplyVmcRootOffset();

        // Re-measure neck after rotation; residual translation in rig-local space.
        var neckLocalAfter = rig.InverseTransformPoint(neckTransform.position);
        var headLocal = rig.InverseTransformPoint(headTransform.position);
        var residual = headLocal - neckLocalAfter;
        _vmcRootOffset.x = residual.x;
        _vmcRootOffset.z = residual.z;
        ApplyVmcRootOffset();
    }

    private void StartVmcReceiver()
    {
        if (vmcReceiver != null) return;
        _vmcRootOffset = VmcRootOffset.Zero;
        _vmcAlignmentPending = true;
        _vmcRootOffsetGO = new GameObject("EmbodyVmcRootOffset_" + MotionControlNames.VmcRoot);
        _vmcRootOffsetGO.transform.SetParent(SuperController.singleton.navigationRig, false);
        _vmcRootOffsetGO.transform.localPosition = Vector3.zero;
        _vmcRootOffsetGO.transform.localRotation = Quaternion.identity;


        _vmcRootGO = new GameObject("EmbodyVmcRoot_" + MotionControlNames.VmcRoot);
        _vmcRootGO.transform.SetParent(_vmcRootOffsetGO.transform, false);
        _vmcRootGO.transform.localPosition = Vector3.zero;
        _vmcRootGO.transform.localRotation = Quaternion.identity;
        foreach (var boneName in MotionControlNames.VmcBones)
        {
            var go = new GameObject("EmbodyVmc_" + boneName);
            go.transform.SetParent(_vmcRootGO.transform, false);
            _vmcBoneGOs[boneName] = go;
        }
        vmcReceiver = new VmcReceiverSource();
        vmcReceiver.Start(VmcReceiverSource.DefaultPort, _vmcRootGO.transform, ex =>
        SuperController.LogError($"Embody: Failed to start VMC receiver on port {VmcReceiverSource.DefaultPort}: {ex.Message}"));
        foreach (var boneName in MotionControlNames.VmcBones)
        {
            vmcReceiver.RegisterBoneMirror(boneName, _vmcBoneGOs[boneName].transform);
        }
        if (rootMotionControl != null && !rootMotionControl.enabled)
        {
            rootMotionControl.enabled = true;
        }
        foreach (var mc in vmcBoneMotionControls)
        {
            if (mc != null && !mc.enabled)
            {
                mc.enabled = true;
            }
        }
    }

        private void StopVmcReceiver()
    {
        if (vmcReceiver == null) return;
        _vmcAlignmentPending = false;
        _vmcRootOffset = VmcRootOffset.Zero;
        vmcReceiver.Stop();
        vmcReceiver = null;

        if (_vmcRootGO != null)
        {
            Destroy(_vmcRootGO);
            _vmcRootGO = null;
        }
        if (_vmcRootOffsetGO != null)
        {
            Destroy(_vmcRootOffsetGO);
            _vmcRootOffsetGO = null;
        }
        foreach (var kvp in _vmcBoneGOs.ToList())
        {
            if (kvp.Value != null)
            {
                Destroy(kvp.Value);
            }
        }
        _vmcBoneGOs.Clear();
        if (rootMotionControl != null && rootMotionControl.enabled)
        {
            rootMotionControl.enabled = false;
        }
        foreach (var mc in vmcBoneMotionControls)
        {
            if (mc != null && mc.enabled)
            {
                mc.enabled = false;
            }
        }
    }

        private void Update()
    {
        vmcReceiver?.Update();
        if (_vmcAlignmentPending && vmcReceiver != null && vmcReceiver.State.MessageCount > 0)
        {
            // The receiver applies the neck pose from the latest OSC packet each frame;
            // run the alignment once real data is available.
            AlignVmcRootWithHead();
            _vmcAlignmentPending = false;
        }
    }

    public override void OnEnable()
    {
        base.OnEnable();

                if (useVMCJSON.val)
            StartVmcReceiver();
        TryBindTrackers();
    }

    public void RefreshHands()
    {
        if (!enabled) return;

        ReleaseFingers();
        foreach (var c in controllers.Where(c => c.handControl != null))
            Release(c);

        Bind(leftHandMotionControl);
        Bind(rightHandMotionControl);
        BindFingers();
    }

    public void TryBindTrackers()
    {
        // Invalidate the alignment so possession poses are re-aligned on the next update.
        _vmcAlignmentPending = true;

        if(Bind(headMotionControl))
            StartCoroutine(KeepHeadInPlaceCo(NavigationRigSnapshot.Snap()));
        Bind(leftHandMotionControl);
        Bind(rightHandMotionControl);
        BindFingers();
        foreach (var motionControl in viveTrackers)
            Bind(motionControl);
        if (useVMCJSON.val)
        {
            Bind(rootMotionControl);
            foreach (var mc in vmcBoneMotionControls)
                Bind(mc);
        }
    }

    private static IEnumerator KeepHeadInPlaceCo(NavigationRigSnapshot rigSnapshot)
    {
        // Once bound, prevent vam from moving the head elsewhere due to world scale change
        yield return new WaitForEndOfFrame();
        rigSnapshot.Restore();
        yield return 0f;
        rigSnapshot.Restore();
    }

    private bool Bind(MotionControllerWithCustomPossessPoint motionControl)
    {
        var controllerWithSnapshot = FindController(motionControl);
        if (controllerWithSnapshot == null)
            return false;
        if (controllerWithSnapshot.active)
            return false;

        var controller = controllerWithSnapshot.controller;
        controller.startedPossess = true;

        if (motionControl.name == MotionControlNames.Head)
        {
            if (motionControl.mappedControllerName == VamConstants.HeadControlName)
            {
                // Reduce the stretch between the head and the eye by matching the controller and the head bone
                controller.control.position = context.bones.First(b => b.name == VamConstants.HeadBoneName).transform.position;
                AdjustHeadToEyesOffset();
            }

            if (motionControl.currentMotionControl == SuperController.singleton.centerCameraTarget.transform)
            {
                UserPreferences.singleton.headCollider.gameObject.SetActive(false);
                SuperController.singleton.AlignRigAndController(controller, motionControl);
            }
            else
            {
                SuperController.singleton.AlignTransformAndController(controller, motionControl);
            }
        }
        else
        {
            if (motionControl.controlRotation)
                controller.control.rotation = motionControl.controllerPointTransform.rotation;
            if (motionControl.controlPosition)
                controller.control.position = motionControl.controllerPointTransform.position;
        }

        controllerWithSnapshot.active = true;
        controllerWithSnapshot.snapshot = FreeControllerV3Snapshot.Snap(controller);
        Possess(motionControl, controller);

        return true;
    }

    public void BindFingers()
    {
        if (leftHandMotionControl.enabled && leftHandMotionControl.fingersTracking && _leftHandController.handControl != null && leftHandMotionControl.mappedControllerName == VamConstants.LeftHandControlName)
        {
            if (leftHandMotionControl.fingersTracking)
                _leftHandController.handControl.allowPossessFingerControlJSON.val = true;
            _leftHandController.handControl.possessed = true;
        }
        if (rightHandMotionControl.enabled && rightHandMotionControl.fingersTracking && _rightHandController.handControl != null && rightHandMotionControl.mappedControllerName == VamConstants.RightHandControlName)
        {
            if (rightHandMotionControl.fingersTracking)
                _rightHandController.handControl.allowPossessFingerControlJSON.val = true;
            _rightHandController.handControl.possessed = true;
        }
    }

    public void ReleaseFingers()
    {
        if (_leftHandController?.handControl != null)
            _leftHandController.handControl.possessed = false;
        if (_rightHandController?.handControl != null)
            _rightHandController.handControl.possessed = false;
    }

    private FreeControllerV3WithSnapshot FindController(MotionControllerWithCustomPossessPoint motionControl)
    {
        if (!motionControl.enabled) return null;
        if (motionControl.mappedControllerName == null) return null;
        if (context.passenger.selectedJSON.val && motionControl.name == MotionControlNames.Head) return null;
        if (context.snug.selectedJSON.val && (motionControl.name == MotionControlNames.LeftHand || motionControl.name == MotionControlNames.RightHand))
        {
            if (motionControl.name == MotionControlNames.LeftHand && motionControl.mappedControllerName != VamConstants.LeftHandControlName)
                SuperController.LogError($"Embody: Left hand control is mapped to {motionControl.mappedControllerName} but since Snug is activated, your setting will be ignored");
            if (motionControl.name == MotionControlNames.RightHand && motionControl.mappedControllerName != VamConstants.RightHandControlName)
                SuperController.LogError($"Embody: Left hand control is mapped to {motionControl.mappedControllerName} but since Snug is activated, your setting will be ignored");
            return null;
        }
        var controllerWithSnapshot = controllers.FirstOrDefault(cs => cs.controller.name == motionControl.mappedControllerName);
        if (controllerWithSnapshot == null) return null;
        var controller = controllerWithSnapshot.controller;
        if (controller.possessed) return null;
        if (!motionControl.SyncMotionControl()) return null;
        return controllerWithSnapshot;
    }

    public override void OnDisable()
    {
        base.OnDisable();

        StopVmcReceiver();
        ReleaseFingers();

        foreach (var c in controllers)
        {
            Release(c);
        }

        UserPreferences.singleton.headCollider.gameObject.SetActive(UserPreferences.singleton.useHeadCollider);
    }

    private static void Release(FreeControllerV3WithSnapshot c)
    {
        if (!c.active) return;

        c.controller.RestorePreLinkState();
        c.controller.possessed = false;
        c.controller.startedPossess = false;

        var mac = c.controller.GetComponent<MotionAnimationControl>();
        if (mac != null)
        {
            mac.suspendPositionPlayback = false;
            mac.suspendRotationPlayback = false;
        }

        if (c.snapshot != null)
        {
            c.controller.canGrabPosition = c.snapshot.canGrabPosition;
            c.controller.canGrabRotation = c.snapshot.canGrabRotation;
            c.controller.RBHoldPositionSpring = c.snapshot.holdPositionSpring;
            c.controller.RBHoldRotationSpring = c.snapshot.holdRotationSpring;
            c.controller.hidden = c.snapshot.hidden;
            c.snapshot = null;
        }

        c.active = false;
    }

    public void OnDestroy()
    {
        StopVmcReceiver();
        foreach (var c in motionControls)
        {
            if (c.trackerPointTransform != null)
                Destroy(c.trackerPointTransform.gameObject);
            if (c.controllerPointTransform != null)
                Destroy(c.controllerPointTransform.gameObject);
        }
    }

    private static void Possess(MotionControllerWithCustomPossessPoint motionControl, FreeControllerV3 controller)
    {
        if (!motionControl.controlPosition && !motionControl.controlRotation) return;

        var sc = SuperController.singleton;

        controller.possessed = true;
        controller.startedPossess = false;

        var mac = controller.GetComponent<MotionAnimationControl>();
        if (mac != null)
        {
            if (motionControl.controlPosition)
                mac.suspendPositionPlayback = true;
            if (motionControl.controlRotation)
                mac.suspendRotationPlayback = true;
        }

        if (!motionControl.keepCurrentPhysicsHoldStrength)
        {
            if (motionControl.controlPosition)
                controller.RBHoldPositionSpring = sc.possessPositionSpring;
            if (motionControl.controlRotation)
                controller.RBHoldRotationSpring = sc.possessRotationSpring;
        }

        var motionControllerRB = motionControl.controllerPointRB;
        FreeControllerV3.SelectLinkState linkState;
        if (!motionControl.controlRotation)
            linkState = FreeControllerV3.SelectLinkState.Position;
        else if (!motionControl.controlPosition)
            linkState = FreeControllerV3.SelectLinkState.Rotation;
        else
            linkState = FreeControllerV3.SelectLinkState.PositionAndRotation;
        controller.SelectLinkToRigidbody(
            motionControllerRB,
            linkState
        );

        controller.canGrabPosition = false;
        controller.canGrabRotation = false;

        controller.hidden = true;
    }

    public void ClearPersonalData()
    {
        foreach (var mc in context.trackers.motionControls)
            mc.ResetToDefault(true);
    }

    public override void StoreJSON(JSONClass jc, bool toProfile, bool toScene)
    {
        base.StoreJSON(jc, toProfile, toScene);

        if (toScene)
        {
            useProfileJSON.StoreJSON(jc);
        }
        useVMCJSON.StoreJSON(jc);

        var doExportProfile = toScene && !useProfileJSON.val || toProfile;
        if (doExportProfile)
        {
            restorePoseAfterPossessJSON.StoreJSON(jc);
        }

        var motionControlsJSON = new JSONClass();
        foreach (var motionControl in motionControls)
            motionControlsJSON[motionControl.name] = motionControl.GetJSON(doExportProfile);
        jc["MotionControls"] = motionControlsJSON;
    }

    public override void RestoreFromJSON(JSONClass jc, bool fromProfile, bool fromScene)
    {
        base.RestoreFromJSON(jc, fromProfile, fromScene);

        if (fromScene)
        {
            useProfileJSON.RestoreFromJSON(jc);
            useVMCJSON.RestoreFromJSON(jc);
        }

        var doImportProfile = fromScene && !useProfileJSON.val || fromProfile;
        if (doImportProfile)
        {
            restorePoseAfterPossessJSON.RestoreFromJSON(jc);
        }
        var motionControlsJSON = jc["MotionControls"].AsObject;
        foreach (var motionControlName in motionControlsJSON.Keys)
        {
            var motionControlJSON = motionControlsJSON[motionControlName];
            var motionControl = motionControls.FirstOrDefault(fc => fc.name == motionControlName);
            motionControl?.RestoreFromJSON(motionControlJSON, doImportProfile);
        }
    }

    public override void ResetToDefault()
    {
        base.ResetToDefault();

        useProfileJSON.SetValToDefault();
        restorePoseAfterPossessJSON.SetValToDefault();
        previewTrackerOffsetJSON.SetValToDefault();
        useVMCJSON.SetValToDefault();

        foreach (var mc in context.trackers.motionControls)
            mc.ResetToDefault();
    }
}
