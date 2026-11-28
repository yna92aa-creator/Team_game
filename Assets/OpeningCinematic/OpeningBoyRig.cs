using System.Collections.Generic;
using UnityEngine;

internal sealed class OpeningBoyRig
{
    readonly Transform root, upperArm, forearm, wrist;
    readonly Vector3 upperArmOffset, forearmOffset, wristOffset;
    readonly Quaternion upperArmRest, forearmRest, wristRest;
    readonly Quaternion rootToFacing, handFromGripBasis;
    readonly Vector3 wristToGrip;
    readonly List<FingerJoint> fingers;
    readonly Transform[] thumb, index;
    readonly Vector3 thumbTip, indexTip;
    readonly Vector3 indexRestPosition;
    readonly Transform[][] freeFingers;
    readonly Vector3[] freeFingerTips;
    readonly float metres;

    struct FingerJoint
    {
        public Transform bone;
        public Quaternion rest;
        public Vector3 curlAxis;
        public float maxDegrees;
        public float paperFanDegrees;
    }

    OpeningBoyRig(Transform root, Dictionary<string, Transform> bones, float metres)
    {
        this.root = root;
        this.metres = metres;
        upperArm = bones["RightArm"];
        forearm = bones["RightForeArm"];
        wrist = bones["RightHand"];
        upperArmOffset = upperArm.localPosition;
        forearmOffset = forearm.localPosition;
        wristOffset = wrist.localPosition;
        upperArmRest = upperArm.localRotation;
        forearmRest = forearm.localRotation;
        wristRest = wrist.localRotation;
        Vector3 right = bones["RightShoulder"].position - bones["LeftShoulder"].position;
        Quaternion modelFacing = Quaternion.LookRotation(Vector3.Cross(right, root.up), root.up);
        rootToFacing = Quaternion.Inverse(modelFacing) * root.rotation;
        Vector3 marker = bones["RightGrip"].position - wrist.position;
        wristToGrip = Quaternion.Inverse(wrist.rotation) * marker;
        handFromGripBasis = Quaternion.Inverse(Quaternion.LookRotation(marker, root.up)) * wrist.rotation;

        thumb = new[] { bones["RightThumb1"], bones["RightThumb2"], bones["RightThumb3"] };
        index = new[] { bones["RightIndex1"], bones["RightIndex2"], bones["RightIndex3"] };
        thumbTip = FingertipOffset(thumb);
        indexTip = FingertipOffset(index);
        indexRestPosition = index[0].localPosition;
        freeFingers = new[] {
            new[] { bones["RightMiddle1"], bones["RightMiddle2"], bones["RightMiddle3"] },
            new[] { bones["RightRing1"], bones["RightRing2"], bones["RightRing3"] },
            new[] { bones["RightLittle1"], bones["RightLittle2"], bones["RightLittle3"] }
        };
        freeFingerTips = System.Array.ConvertAll(freeFingers, FingertipOffset);
        fingers = new List<FingerJoint>(15);
        foreach (string digit in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
        {
            for (int i = 1; i <= 3; i++)
            {
                Transform joint = bones["Right" + digit + i];
                Vector3 along = i < 3
                    ? bones["Right" + digit + (i + 1)].position - joint.position
                    : joint.position - joint.parent.position;
                fingers.Add(new FingerJoint
                {
                    bone = joint,
                    rest = joint.localRotation,
                    curlAxis = joint.InverseTransformDirection(Vector3.Cross(along.normalized, -root.up).normalized),
                    maxDegrees = digit == "Thumb" ? 21 : i == 1 ? 62 : i == 2 ? 75 : 38,
                    paperFanDegrees = i != 1 ? 0 : digit switch
                    {
                        "Thumb" => 8,
                        "Index" => 42,
                        "Middle" => 1,
                        "Ring" => -28,
                        _ => -48
                    }
                });
            }
        }
        SetVisible(false);
    }

    public static OpeningBoyRig Bind(Transform root, float metres)
    {
        var bones = new Dictionary<string, Transform>();
        foreach (var part in root.GetComponentsInChildren<Transform>(true))
            bones.TryAdd(part.name, part);

        foreach (string key in new[] { "RightShoulder", "LeftShoulder", "RightArm", "RightForeArm", "RightHand", "RightGrip" })
            if (!bones.ContainsKey(key))
                return null;
        foreach (string digit in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
            for (int i = 1; i <= 3; i++)
                if (!bones.ContainsKey("Right" + digit + i))
                    return null;

        return new OpeningBoyRig(root, bones, metres);
    }

    public void SetVisible(bool visible)
    {
        if (root.gameObject.activeSelf != visible)
            root.gameObject.SetActive(visible);
    }

    public void Pose(Vector3 eye, Quaternion view, Vector3 grip, Vector3 approach, Vector3 handUp,
        float curl, float bodyLowering, bool doorReach, float paperPinch, Vector3 thumbContact, Vector3 indexContact, Vector3 pageNormal)
    {
        var facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(view * Vector3.forward, Vector3.up));
        root.rotation = facing * rootToFacing;
        upperArm.SetLocalPositionAndRotation(upperArmOffset, upperArmRest);
        forearm.SetLocalPositionAndRotation(forearmOffset, forearmRest);
        wrist.SetLocalPositionAndRotation(wristOffset, wristRest);

        Vector3 shoulder = eye + facing * new Vector3(.155f, -.35f - .105f * bodyLowering,
            .045f - .075f * bodyLowering) * metres;
        root.position += shoulder - upperArm.position;
        Quaternion gripRotation = Quaternion.LookRotation(approach, handUp) * handFromGripBasis;
        Vector3 target = grip - gripRotation * wristToGrip;
        Vector3 delta = target - shoulder;
        float lengthA = Vector3.Distance(shoulder, forearm.position);
        float lengthB = Vector3.Distance(forearm.position, wrist.position);
        if (doorReach)
        {
            float leanDistance = Mathf.Clamp(delta.magnitude - (lengthA + lengthB) * .94f, 0, .115f * metres);
            Vector3 lean = delta.normalized * leanDistance;
            root.position += lean;
            shoulder += lean;
            delta -= lean;
        }

        float distance = Mathf.Max(.001f, delta.magnitude);
        Vector3 axis = delta / distance;
        float extension = Mathf.Clamp(distance / ((lengthA + lengthB) * .985f), 1, doorReach ? 1.09f : 10f);
        forearm.localPosition *= extension;
        wrist.localPosition *= extension;
        lengthA *= extension;
        lengthB *= extension;
        distance = Mathf.Min(distance, (lengthA + lengthB) * .999f);
        target = shoulder + axis * distance;
        float along = (lengthA * lengthA - lengthB * lengthB + distance * distance) / (2 * distance);
        along = Mathf.Clamp(along, -lengthA, lengthA);
        float bend = Mathf.Sqrt(Mathf.Max(0, lengthA * lengthA - along * along));
        Vector3 bendDirection = Vector3.ProjectOnPlane(facing * new Vector3(.46f, -1, -.12f), axis).normalized;
        Vector3 elbow = shoulder + axis * along + bendDirection * bend;
        upperArm.rotation = Quaternion.FromToRotation(forearm.position - shoulder, elbow - shoulder) * upperArm.rotation;
        forearm.rotation = Quaternion.FromToRotation(wrist.position - forearm.position, target - forearm.position) * forearm.rotation;
        wrist.rotation = gripRotation;

        index[0].localPosition = indexRestPosition;
        foreach (var finger in fingers)
        {
            if (!doorReach && (finger.bone == thumb[0] || finger.bone == thumb[1] || finger.bone == thumb[2]))
            {
                finger.bone.localRotation = finger.rest;
                continue;
            }
            finger.bone.localRotation = finger.rest * Quaternion.AngleAxis(curl * finger.maxDegrees, finger.curlAxis);
            if (paperPinch > 0 && finger.paperFanDegrees != 0)
                finger.bone.rotation = Quaternion.AngleAxis(paperPinch * finger.paperFanDegrees, handUp) * finger.bone.rotation;
        }

        if (!doorReach)
            AimStraightThumb(thumbContact, paperPinch);

        if (paperPinch > 0)
        {
            // Keep the thumb on the cover and extend the index behind it.
            // Move the palm-side bulge behind the cover before posing the rest of the index.
            Vector3 intoCover = Vector3.ProjectOnPlane(indexContact - index[0].position, pageNormal).normalized;
            index[0].position += (intoCover * (.020f + .035f * bodyLowering) - pageNormal * .023f) * (metres * paperPinch);
            FitFingertip(index, indexTip, indexContact, paperPinch);
            for (int i = 0; i < freeFingers.Length; i++)
            {
                Transform[] digit = freeFingers[i];
                Vector3 tip = digit[2].TransformPoint(freeFingerTips[i]);
                Vector3 alongPage = Vector3.ProjectOnPlane(tip - indexContact, pageNormal);
                Vector3 supportPoint = indexContact + alongPage * .70f -
                    pageNormal * ((.012f + .008f * i) * metres);
                FitFingertip(digit, freeFingerTips[i], supportPoint, paperPinch);
            }
        }
    }

    void AimStraightThumb(Vector3 contact, float weight)
    {
        Transform baseJoint = thumb[0];
        Transform middle = thumb[1];
        Transform tip = thumb[2];
        Vector3 axis = middle.position - baseJoint.position;
        middle.rotation = Quaternion.FromToRotation(tip.position - middle.position, axis) * middle.rotation;
        tip.rotation = Quaternion.FromToRotation(tip.TransformVector(thumbTip), axis) * tip.rotation;
        baseJoint.rotation = Quaternion.Slerp(Quaternion.identity,
            Quaternion.FromToRotation(tip.TransformPoint(thumbTip) - baseJoint.position, contact - baseJoint.position),
            weight) * baseJoint.rotation;
    }

    static Vector3 FingertipOffset(Transform[] digit)
    {
        Vector3 distal = digit[2].position - digit[1].position;
        return digit[2].InverseTransformVector(distal * .65f);
    }

    static void FitFingertip(Transform[] digit, Vector3 tipOffset, Vector3 surfaceContact, float weight)
    {
        Transform tip = digit[2];
        Vector3 goal = Vector3.Lerp(tip.TransformPoint(tipOffset), surfaceContact, weight);
        for (int pass = 0; pass < 10; pass++)
        {
            for (int i = digit.Length - 1; i >= 0; i--)
            {
                Transform joint = digit[i];
                Vector3 towardTip = tip.TransformPoint(tipOffset) - joint.position;
                Vector3 towardGoal = goal - joint.position;
                if (towardGoal.sqrMagnitude > .0000001f)
                    joint.rotation = Quaternion.FromToRotation(towardTip, towardGoal) * joint.rotation;
            }
        }
    }
}

