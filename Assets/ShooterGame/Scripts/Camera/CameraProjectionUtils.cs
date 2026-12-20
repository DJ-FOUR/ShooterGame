using UnityEngine;

/// <summary>开场运镜和视角切换共用的投影操作。</summary>
public static class CameraProjectionUtils
{
    /// <summary>矩阵逐元素插值（Unity 的 Matrix4x4 没有内置 Lerp）</summary>
    public static Matrix4x4 LerpMatrix(Matrix4x4 a, Matrix4x4 b, float t)
    {
        Matrix4x4 result = new Matrix4x4();
        for (int i = 0; i < 16; i++)
            result[i] = Mathf.Lerp(a[i], b[i], t);
        return result;
    }

    public static void FinishOrtho(Camera cam, Vector3 position, Quaternion rotation, float orthoSize)
    {
        cam.transform.SetPositionAndRotation(position, rotation);
        cam.orthographic = true;
        cam.orthographicSize = orthoSize;
        cam.ResetProjectionMatrix();
    }
}
