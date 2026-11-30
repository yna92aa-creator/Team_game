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

    OpeningBoyRig(Transform root, Dictionary<string, Transform> bones, Transform[][] digits, float metres)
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

        // digits: thumb, index, middle, ring, little. Each has one to three joints.
        thumb = digits[0];
        index = digits[1];
        thumbTip = FingertipOffset(thumb);
        indexTip = FingertipOffset(index);
        indexRestPosition = index[0].localPosition;
        freeFingers = new[] { digits[2], digits[3], digits[4] };
        freeFingerTips = System.Array.ConvertAll(freeFingers, FingertipOffset);
        fingers = new List<FingerJoint>(15);
        float[] fanDegrees = { 8, 42, 1, -28, -48 };
        for (int d = 0; d < digits.Length; d++)
        {
            Transform[] digit = digits[d];
            for (int i = 0; i < digit.Length; i++)
            {
                Transform joint = digit[i];
                Vector3 along = i < digit.Length - 1 ? digit[i + 1].position - joint.position
                    : joint.childCount > 0 ? joint.GetChild(0).position - joint.position
                    : joint.position - joint.parent.position;
                fingers.Add(new FingerJoint
                {
                    bone = joint,
                    rest = joint.localRotation,
                    curlAxis = joint.InverseTransformDirection(Vector3.Cross(along.normalized, -root.up).normalized),
                    maxDegrees = d == 0 ? 21 : i == 0 ? 62 : i == 1 ? 75 : 38,
                    paperFanDegrees = i == 0 ? fanDegrees[d] : 0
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

        var digits = NamedDigits(bones) ?? DigitsFromHierarchy(bones["RightHand"], bones["RightGrip"], -root.up);
        return digits == null ? null : new OpeningBoyRig(root, bones, digits, metres);
    }

    static readonly string[] DigitNames = { "Thumb", "Index", "Middle", "Ring", "Little" };

    // Use the bone names only when every finger is a proper three-joint chain.
    static Transform[][] NamedDigits(Dictionary<string, Transform> bones)
    {
        var digits = new Transform[DigitNames.Length][];
        for (int d = 0; d < DigitNames.Length; d++)
        {
            digits[d] = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                if (!bones.TryGetValue("Right" + DigitNames[d] + (i + 1), out var joint) ||
                    (i > 0 && joint.parent != digits[d][i - 1]))
                    return null;
                digits[d][i] = joint;
            }
        }
        return digits;
    }

    // Some exported rigs have shuffled finger names, so find the fingers by position instead:
    // the thumb starts furthest towards the palm, then index to little by distance from the thumb.
    static Transform[][] DigitsFromHierarchy(Transform hand, Transform grip, Vector3 palm)
    {
        var chains = new List<Transform[]>();
        foreach (Transform start in hand)
        {
            if (start == grip)
                continue;
            var chain = new List<Transform>();
            for (var joint = start; joint && chain.Count < 3; joint = joint.childCount > 0 ? joint.GetChild(0) : null)
                chain.Add(joint);
            chains.Add(chain.ToArray());
        }
        if (chains.Count != 5)
            return null;

        Vector3 Offset(Transform[] chain) => chain[0].position - hand.position;
        var thumbChain = chains[0];
        foreach (var chain in chains)
            if (Vector3.Dot(Offset(chain), palm) > Vector3.Dot(Offset(thumbChain), palm))
                thumbChain = chain;
        chains.Remove(thumbChain);
        chains.Sort((a, b) => Vector3.Distance(a[0].position, thumbChain[0].position)
            .CompareTo(Vector3.Distance(b[0].position, thumbChain[0].position)));
        chains.Insert(0, thumbChain);
        return chains.ToArray();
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

        // While holding the folder, keep one fixed hand shape and let only the arm move.
        if (!doorReach && heldFingers != null)
        {
            index[0].localPosition = heldIndexPosition;
            for (int i = 0; i < fingers.Count; i++)
                fingers[i].bone.localRotation = heldFingers[i];
            // Rest just the thumb on the front cover, near its lower edge.
            if (paperPinch > 0)
                FitFingertip(thumb, thumbTip, thumbContact, paperPinch);
            return;
        }

        index[0].localPosition = indexRestPosition;
        foreach (var finger in fingers)
        {
            if (!doorReach && System.Array.IndexOf(thumb, finger.bone) >= 0)
            {
                finger.bone.localRotation = finger.rest;
                continue;
            }
            finger.bone.localRotation = finger.rest * Quaternion.AngleAxis(curl * finger.maxDegrees, finger.curlAxis);
            if (paperPinch > 0 && finger.paperFanDegrees != 0)
                finger.bone.rotation = Quaternion.AngleAxis(paperPinch * finger.paperFanDegrees, handUp) * finger.bone.rotation;
        }

        if (!doorReach)
        {
            AimStraightThumb(thumbContact, paperPinch);
            // Bend the thumb the rest of the way so its tip actually touches the front cover.
            if (paperPinch > 0)
                FitFingertip(thumb, thumbTip, thumbContact, paperPinch);
        }

        if (paperPinch > 0)
        {
            // Keep the thumb on the cover and extend the index behind it.
            // Move the palm-side bulge behind the cover before posing the rest of the index.
            Vector3 intoCover = Vector3.ProjectOnPlane(indexContact - index[0].position, pageNormal).normalized;
            // Keep this nudge small: moving the knuckle far out of the hand stretches the palm skin.
            index[0].position += (intoCover * (.020f + .035f * bodyLowering) - pageNormal * .023f) * (.25f * metres * paperPinch);
            FitFingertip(index, indexTip, indexContact, paperPinch);
            for (int i = 0; i < freeFingers.Length; i++)
            {
                Transform[] digit = freeFingers[i];
                Vector3 tip = digit[^1].TransformPoint(freeFingerTips[i]);
                Vector3 alongPage = Vector3.ProjectOnPlane(tip - indexContact, pageNormal);
                Vector3 supportPoint = indexContact + alongPage * .70f -
                    pageNormal * ((.012f + .008f * i) * metres);
                FitFingertip(digit, freeFingerTips[i], supportPoint, paperPinch);
            }
        }
    }

    Quaternion[] heldFingers;
    Vector3 heldIndexPosition;

    // Use a relaxed, slightly curled hand (like the walking pose) for the whole folder pick-up.
    public void HoldRelaxedFingers()
    {
        heldFingers = new Quaternion[fingers.Count];
        for (int i = 0; i < fingers.Count; i++)
        {
            var finger = fingers[i];
            float amount = System.Array.IndexOf(thumb, finger.bone) >= 0 ? .45f : .38f;
            heldFingers[i] = finger.rest * Quaternion.AngleAxis(amount * finger.maxDegrees, finger.curlAxis);
        }
        heldIndexPosition = indexRestPosition;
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
        Transform last = digit[^1];
        if (last.childCount > 0)
        {
            // This rig has one more, unposed bone at the end of the finger; the skin reaches about
            // that bone's length past it, so aim with the real fingertip or it pokes through the paper.
            Transform end = last.GetChild(0);
            Vector3 segment = end.position - last.position;
            return last.InverseTransformPoint(end.position + segment * .9f);
        }
        Vector3 distal = digit.Length > 1 ? last.position - digit[^2].position
            : last.position - last.parent.position;
        return last.InverseTransformVector(distal * .65f);
    }

    static void FitFingertip(Transform[] digit, Vector3 tipOffset, Vector3 surfaceContact, float weight)
    {
        Transform tip = digit[^1];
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

