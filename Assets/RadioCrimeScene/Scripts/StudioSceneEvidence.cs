using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

internal static class StudioSceneEvidence
{
    const string UsbName = "Studio_BrokenUSB";
    const string MarkerName = "Body location tape";

    internal static void EnsureBodyMarker(Transform usb)
    {
        EnsureBodyMarker(usb, usb.position + new Vector3(-.72f, .008f, .19f),
            new Vector3(.84f, 0f, -.54f));
    }

    internal static void EnsureBodyMarker(Transform parent, Vector3 position, Vector3 direction, float tapeWidth = .044f)
    {
        if (parent.Find(MarkerName)) return;

        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (!shader) return;

        var tape = new GameObject(MarkerName, typeof(MeshFilter), typeof(MeshRenderer));
        tape.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
        tape.transform.SetParent(parent, true);

        // 파손된 USB 옆 바닥에 노란 증거 테이프로 시신의 자세를 남긴다.
        Vector2[] outline =
        {
            new(-.10f, .66f), new(-.15f, .74f), new(-.14f, .85f), new(-.08f, .93f),
            new(.02f, .95f), new(.12f, .91f), new(.16f, .82f), new(.14f, .72f), new(.09f, .66f),
            new(.23f, .61f), new(.42f, .47f), new(.54f, .28f), new(.47f, .22f),
            new(.34f, .38f), new(.22f, .44f), new(.19f, .03f), new(.23f, -.35f),
            new(.38f, -.78f), new(.24f, -.83f), new(.09f, -.43f), new(.02f, -.19f),
            new(-.08f, -.42f), new(-.17f, -.84f), new(-.32f, -.81f), new(-.24f, -.37f),
            new(-.20f, .06f), new(-.23f, .39f), new(-.38f, .22f), new(-.47f, .28f),
            new(-.38f, .48f), new(-.22f, .62f),
        };
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i < outline.Length; i++)
        {
            var start = outline[i];
            var end = outline[(i + 1) % outline.Length];
            var perpendicular = Vector2.Perpendicular((end - start).normalized) * (tapeWidth * .5f);
            int first = vertices.Count;
            foreach (var corner in new[] { start + perpendicular, end + perpendicular, end - perpendicular, start - perpendicular })
                vertices.Add(new Vector3(corner.x, 0f, corner.y));
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
        var mesh = new Mesh { name = MarkerName };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        tape.GetComponent<MeshFilter>().mesh = mesh;

        var material = new Material(shader) { color = new Color32(255, 211, 25, 255) };
        var renderer = tape.GetComponent<MeshRenderer>();
        renderer.material = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    internal static void CaptureReportPhoto(RawImage photo)
    {
        if (!photo || photo.texture) return;
        var usb = GameObject.Find(UsbName);
        if (!usb) return;
        EnsureBodyMarker(usb.transform);

        var photoCamera = new GameObject("Studio case photo camera").AddComponent<Camera>();
        photoCamera.enabled = false;
        photoCamera.clearFlags = CameraClearFlags.SolidColor;
        photoCamera.backgroundColor = new Color32(33, 27, 23, 255);
        photoCamera.fieldOfView = 48f;
        photoCamera.nearClipPlane = .05f;
        photoCamera.farClipPlane = 12f;
        var position = usb.transform.position;
        photoCamera.transform.position = position + new Vector3(2.75f, 2.22f, 1.03f);
        photoCamera.transform.LookAt(position + new Vector3(-.43f, .31f, -.40f));

        var destination = new RenderTexture(640, 360, 24) { name = "DJ room report photo" };
        photoCamera.aspect = (float)destination.width / destination.height;
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = destination };
        if (RenderPipeline.SupportsRenderRequest(photoCamera, request))
        {
            RenderPipeline.SubmitRenderRequest(photoCamera, request);
            photo.texture = destination;
        }
        else
        {
            Object.Destroy(destination);
        }
        Object.Destroy(photoCamera.gameObject);
    }
}
