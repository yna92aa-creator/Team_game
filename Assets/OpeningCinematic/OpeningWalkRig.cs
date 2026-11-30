using System.Collections.Generic;
using UnityEngine;

internal sealed class OpeningWalkRig
{
    readonly Transform root;
    readonly Leg left, right;
    readonly Transform leftArm, rightArm, leftForearm, rightForearm;
    readonly Transform head;
    readonly Quaternion leftArmRest, rightArmRest, leftForearmRest, rightForearmRest;
    readonly Quaternion headRest;
    readonly Quaternion facingOffset;
    readonly Vector3 rootFromGround;
    readonly List<(Transform bone, Quaternion relaxed)> fingers = new();

    sealed class Leg
    {
        readonly Transform thigh, shin, ankle;
        readonly Quaternion thighRest, shinRest, ankleRest;
        readonly Vector3 shinRestPosition, ankleRestPosition;
        readonly Quaternion ankleFromFacing;
        public readonly float AnkleHeight;

        public Leg(Transform thigh, Transform shin, Transform ankle, Quaternion facing, float floor)
        {
            this.thigh = thigh;
            this.shin = shin;
            this.ankle = ankle;
            thighRest = thigh.localRotation;
            shinRest = shin.localRotation;
            ankleRest = ankle.localRotation;
            shinRestPosition = shin.localPosition;
            ankleRestPosition = ankle.localPosition;
            ankleFromFacing = Quaternion.Inverse(facing) * ankle.rotation;
            AnkleHeight = ankle.position.y - floor;
        }

        public void Pose(Vector3 goal, Quaternion facing, float toePitch)
        {
            thigh.localRotation = thighRest;
            shin.SetLocalPositionAndRotation(shinRestPosition, shinRest);
            ankle.SetLocalPositionAndRotation(ankleRestPosition, ankleRest);
            Vector3 hip = thigh.position;
            float a = Vector3.Distance(hip, shin.position);
            float b = Vector3.Distance(shin.position, ankle.position);
            Vector3 offset = goal - hip;
            float requested = offset.magnitude;
            var axis = requested > .001f ? offset / requested : Vector3.down;
            float stretch = Mathf.Clamp(requested / ((a + b) * .998f), 1f, 1.14f);
            shin.localPosition *= stretch;
            ankle.localPosition *= stretch;
            a *= stretch;
            b *= stretch;
            float length = Mathf.Clamp(requested, Mathf.Abs(a - b) + .001f, (a + b) * .999f);
            float along = (a * a - b * b + length * length) / (2 * length);
            float bend = Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            var forwardKnee = Vector3.ProjectOnPlane(facing * Vector3.forward, axis).normalized;
            Vector3 knee = hip + axis * along + forwardKnee * bend;
            thigh.rotation = Quaternion.FromToRotation(shin.position - hip, knee - hip) * thigh.rotation;
            shin.rotation = Quaternion.FromToRotation(ankle.position - shin.position, hip + axis * length - shin.position) * shin.rotation;
            ankle.rotation = facing * Quaternion.Euler(toePitch, 0, 0) * ankleFromFacing;
        }
    }

    OpeningWalkRig(Transform root, Dictionary<string, Transform> bones)
    {
        this.root = root;
        var side = bones["RightShoulder"].position - bones["LeftShoulder"].position;
        var modelFacing = Quaternion.LookRotation(Vector3.Cross(side, root.up), root.up);
        facingOffset = Quaternion.Inverse(modelFacing) * root.rotation;
        // This FBX is authored with its origin at the shoe soles. Its imported
        // skinned bounds include padding below the visible feet.
        float floor = root.position.y;
        rootFromGround = Quaternion.Inverse(modelFacing) * (root.position - new Vector3(root.position.x, floor, root.position.z));
        left = new Leg(bones["LeftUpLeg"], bones["LeftLeg"], bones["LeftFoot"], modelFacing, floor);
        right = new Leg(bones["RightUpLeg"], bones["RightLeg"], bones["RightFoot"], modelFacing, floor);
        leftArm = bones["LeftArm"];
        rightArm = bones["RightArm"];
        leftForearm = bones["LeftForeArm"];
        rightForearm = bones["RightForeArm"];
        bones.TryGetValue("Head", out head);
        if (head)
            headRest = head.localRotation;
        leftArmRest = leftArm.localRotation;
        rightArmRest = rightArm.localRotation;
        leftForearmRest = leftForearm.localRotation;
        rightForearmRest = rightForearm.localRotation;
        // The FBX is in a T-pose with flat fingers and palms facing down.
        if (bones.TryGetValue("LeftHand", out var leftHand))
            RelaxFingers(leftHand, -root.up);
        if (bones.TryGetValue("RightHand", out var rightHand))
            RelaxFingers(rightHand, -root.up);
        SetVisible(false);
    }

    void RelaxFingers(Transform hand, Vector3 palm)
    {
        // The thumb is the chain that starts furthest towards the palm.
        Transform thumb = null;
        float deepest = float.MinValue;
        foreach (Transform chain in hand)
        {
            float depth = Vector3.Dot(chain.position - hand.position, palm);
            if (depth > deepest)
            {
                deepest = depth;
                thumb = chain;
            }
        }

        // The little finger is the chain that starts furthest from the thumb.
        Transform little = null;
        float furthest = float.MinValue;
        foreach (Transform chain in hand)
        {
            float distance = Vector3.Distance(chain.position, thumb.position);
            if (distance > furthest)
            {
                furthest = distance;
                little = chain;
            }
        }

        foreach (Transform chain in hand)
        {
            bool isThumb = chain == thumb;
            // Curl the little finger a bit more; on the right hand it is a single bone.
            float extra = chain != little ? 1f : chain.childCount > 0 ? 1.2f : 1.8f;
            int joint = 0;
            for (var bone = chain; bone; bone = bone.childCount > 0 ? bone.GetChild(0) : null, joint++)
            {
                Vector3 along = bone.childCount > 0
                    ? bone.GetChild(0).position - bone.position
                    : bone.position - bone.parent.position;
                Vector3 axis = Vector3.Cross(along.normalized, palm);
                if (axis.sqrMagnitude < .0001f)
                    continue;
                float degrees = isThumb ? 10f : extra * joint switch { 0 => 22f, 1 => 34f, _ => 22f };
                var localAxis = bone.InverseTransformDirection(axis.normalized);
                fingers.Add((bone, bone.localRotation * Quaternion.AngleAxis(degrees, localAxis)));
            }
        }
    }

    public static OpeningWalkRig Bind(Transform root)
    {
        var mesh = root.GetComponentInChildren<SkinnedMeshRenderer>();
        if (!mesh)
            return null;

        var bones = new Dictionary<string, Transform>();
        foreach (var part in root.GetComponentsInChildren<Transform>(true))
            bones.TryAdd(part.name, part);

        foreach (var name in new[]
        {
            "RightShoulder", "LeftShoulder", "LeftUpLeg", "LeftLeg", "LeftFoot",
            "RightUpLeg", "RightLeg", "RightFoot", "LeftArm", "RightArm", "LeftForeArm", "RightForeArm"
        })
            if (!bones.ContainsKey(name))
                return null;

        mesh.updateWhenOffscreen = true;
        return new OpeningWalkRig(root, bones);
    }

    public void SetVisible(bool visible)
    {
        if (root.gameObject.activeSelf != visible)
            root.gameObject.SetActive(visible);
    }

    public void Pose(Vector3 ground, Quaternion facing, float walked, float spacing, float metres, float standing, Vector3 gazeTarget)
    {
        root.rotation = facing * facingOffset;
        float cycle = 2 * spacing;
        float armSwing = Mathf.Sin(walked * Mathf.PI / spacing) * (1 - standing);
        root.position = ground + facing * rootFromGround +
            // Crouch slightly while walking, but straighten the legs when standing still.
            Vector3.up * (Mathf.Abs(armSwing) * .014f - .053f * (1 - standing)) * metres;
        PoseFoot(left, ground, facing, walked, cycle, 0, -.115f, metres, standing);
        PoseFoot(right, ground, facing, walked, cycle, spacing, .115f, metres, standing);
        PoseArm(leftArm, leftForearm, leftArmRest, leftForearmRest, facing, -.12f, armSwing);
        PoseArm(rightArm, rightForearm, rightArmRest, rightForearmRest, facing, .12f, -armSwing);
        foreach (var (bone, relaxed) in fingers)
            bone.localRotation = relaxed;
        if (head)
        {
            head.localRotation = headRest;
            Vector3 toTarget = gazeTarget - head.position;
            float horizontal = Vector3.ProjectOnPlane(toTarget, Vector3.up).magnitude;
            float pitch = -Mathf.Atan2(toTarget.y, horizontal) * Mathf.Rad2Deg;
            head.rotation = Quaternion.AngleAxis(Mathf.Clamp(pitch, -35f, 35f) * standing,
                facing * Vector3.right) * head.rotation;
        }
    }

    static void PoseFoot(Leg leg, Vector3 ground, Quaternion facing, float walked, float cycle,
        float stagger, float lateral, float metres, float standing)
    {
        float phase = (walked + .24f - stagger) / cycle;
        float integer = Mathf.Floor(phase);
        float swing = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.43f, 1, phase - integer));
        float forward = ((integer + swing) * cycle + stagger - walked) * (1 - standing);
        float lift = Mathf.Sin(swing * Mathf.PI) * (1 - standing);
        var target = ground + facing * new Vector3(lateral * metres,
            leg.AnkleHeight + lift * .12f * metres, forward * metres);
        leg.Pose(target, facing, -13f * lift);
    }

    static void PoseArm(Transform upper, Transform lower, Quaternion upperRest, Quaternion lowerRest,
        Quaternion facing, float lateral, float swing)
    {
        upper.localRotation = upperRest;
        lower.localRotation = lowerRest;
        var direction = facing * new Vector3(lateral, -1f, swing * .30f);
        upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, direction) * upper.rotation;
    }
}

