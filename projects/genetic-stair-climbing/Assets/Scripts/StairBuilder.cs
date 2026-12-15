using UnityEngine;

/// <summary>
/// 평지 + 계단을 절차적으로 생성.
/// 개체끼리 충돌을 꺼놨기 때문에 계단 1세트를 전체 개체가 공유한다.
/// </summary>
public static class StairBuilder
{
    public static GameObject Build(float stepHeight, float stepDepth, int stepCount,
                                   float width, float flatLength, int layer)
    {
        var root = new GameObject("Course");

        // stepHeight 가 0 이면 계단 없이 긴 평지만 (커리큘럼 1단계)
        bool flatOnly = stepHeight < 0.005f;
        float groundLen = flatOnly ? flatLength + stepCount * stepDepth + 2f
                                   : flatLength + 2f;

        // 출발 평지: 윗면 y = 0
        MakeBox(root, "Ground",
                new Vector3(0f, -0.5f, groundLen * 0.5f - 2f),
                new Vector3(width, 1f, groundLen), layer);

        if (flatOnly) return root;

        // 계단: i번째 계단 윗면 = (i+1) * stepHeight
        for (int i = 0; i < stepCount; i++)
        {
            float top = (i + 1) * stepHeight;
            float z = flatLength + i * stepDepth + stepDepth * 0.5f;
            MakeBox(root, "Step" + i,
                    new Vector3(0f, top - 0.5f, z),
                    new Vector3(width, 1f, stepDepth), layer);
        }

        return root;
    }

    static void MakeBox(GameObject root, string name, Vector3 center, Vector3 size, int layer)
    {
        var go = new GameObject(name);
        go.layer = layer;
        go.transform.SetParent(root.transform, true);
        go.transform.position = center;

        var bc = go.AddComponent<BoxCollider>();
        bc.size = size;

        var vis = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.Destroy(vis.GetComponent<BoxCollider>());
        vis.transform.SetParent(go.transform, false);
        vis.transform.localScale = size;
        vis.GetComponent<Renderer>().material.color = new Color(0.32f, 0.34f, 0.38f);
    }
}
