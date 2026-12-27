using System;
using System.Runtime.InteropServices;
using UniGLTF.SpringBoneJobs.Blittables;
using UnityEngine;
using VRM;
using UniVRM10;
using System.Diagnostics;

public class AvatarGravityController : MonoBehaviour
{
    [Header("Impact Settings")]
    [Tooltip("How much motion from window drag affects SpringBones")]
    public float impactMultiplier = 0.05f;

    [Header("Debug")]
    public bool showDebugForce = true;
    public Color debugColor = Color.cyan;

    private Vector2Int previousWindowPos;
    private Vector3 currentForce;

    private VRMSpringBone[] springBones;
    private Vrm10Instance vrm10Instance;
    private IntPtr unityHWND;
    private bool hasPreviousPosition;

    void Start()
    {
        springBones = GetComponentsInChildren<VRMSpringBone>(true);
        vrm10Instance = GetComponentInParent<Vrm10Instance>();
    }

    void Update()
    {
        if (!TryGetWindowPosition(out var position))
        {
            ResetMotion();
            return;
        }

        ApplyWindowPosition(position);
    }

    private void ApplyWindowPosition(Vector2Int position)
    {
        // The first valid sample is a baseline, not a drag from the screen origin.
        var delta = hasPreviousPosition ? position - previousWindowPos : Vector2Int.zero;
        previousWindowPos = position;
        hasPreviousPosition = true;
        var force = new Vector3(-delta.x, delta.y, 0).normalized * impactMultiplier;
        SetWindowForce(force);
    }

    private void SetWindowForce(Vector3 force)
    {
        // Clear once when movement stops. Leave idle models entirely untouched.
        if (force.sqrMagnitude == 0f && currentForce.sqrMagnitude == 0f) return;
        currentForce = force;
        foreach (var spring in springBones)
        {
            if (spring != null) spring.ExternalForce = force;
        }

        // UniVRM adds ExternalForce to each joint's own gravity in the solver.
        // Address the registered VRM root, not the window or a joint transform.
        if (vrm10Instance != null)
        {
            vrm10Instance.Runtime.SpringBone.SetModelLevel(vrm10Instance.transform,
                new BlittableModelLevel { ExternalForce = force });
        }
    }

    private void ResetMotion()
    {
        hasPreviousPosition = false;
        SetWindowForce(Vector3.zero);
    }

    void OnDisable()
    {
        ResetMotion();
        unityHWND = IntPtr.Zero;
    }

    void OnDrawGizmos()
    {
        if (!showDebugForce) return;

        Gizmos.color = debugColor;
        Gizmos.DrawLine(transform.position, transform.position + currentForce);
        Gizmos.DrawSphere(transform.position + currentForce, 0.02f);
    }

    #region Windows API

    private bool TryGetWindowPosition(out Vector2Int position)
    {
        position = Vector2Int.zero;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (unityHWND == IntPtr.Zero)
        {
            using var process = Process.GetCurrentProcess();
            unityHWND = process.MainWindowHandle;
        }
        if (unityHWND != IntPtr.Zero && GetWindowRect(unityHWND, out var rect))
        {
            position = new Vector2Int(rect.left, rect.top);
            return true;
        }
        unityHWND = IntPtr.Zero;
#endif
        return false;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int left, top, right, bottom;
    }

    #endregion
}
