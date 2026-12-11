// Final_ProceduralMesh.cs
// 기말 프로젝트 — 우리 코드로 메시를 만드는 스크립트들의 공통 부분
//
// Mid_ProceduralMesh와 같은 방식(정점 + 삼각형 → Mesh)에 세 가지를 더함
//   1) 정점 색(colors): 연꽃잎처럼 뿌리는 하얗고 끝은 분홍인 그라데이션 (S20 VertexColor 방식)
//   2) UV(uvs): 텍스처를 입히기 위한 좌표 (S17). S23 bilinear patch처럼 메시를 만든 (u, v)를 그대로 UV로 씀
//   3) 재질이 비어 있으면 우리 툰 셰이더(CG/Final_Toon)로 재질을 자동으로 만듦
// Mid 폴더는 그대로 두기 위해 따로 만듦.
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public abstract class Final_ProceduralMesh : MonoBehaviour
{
    [Header("재질 (비워 두면 Base Color로 툰 재질을 자동으로 만듦)")]
    public Material material;
    public Color baseColor = Color.white;

    protected readonly List<Vector3> vertices = new List<Vector3>();
    protected readonly List<Color> colors = new List<Color>();
    protected readonly List<Vector2> uvs = new List<Vector2>();
    protected readonly List<int> triangles = new List<int>();

    Mesh mesh;
    Material autoMaterial;
    bool dirty;

    protected virtual void OnEnable() { Rebuild(); }
    protected virtual void OnValidate() { dirty = true; }

    protected virtual void Update()
    {
        if (!dirty) return;
        dirty = false;
        Rebuild();
    }

    protected abstract void BuildShape();

    public void Rebuild()
    {
        vertices.Clear();
        colors.Clear();
        uvs.Clear();
        triangles.Clear();
        BuildShape();

        if (mesh == null)
        {
            mesh = new Mesh();
            mesh.name = GetType().Name;
            mesh.hideFlags = HideFlags.DontSave;
        }
        mesh.Clear();
        if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        if (colors.Count == vertices.Count) mesh.SetColors(colors);   // 정점 색을 쓴 메시만
        if (uvs.Count == vertices.Count) mesh.SetUVs(0, uvs);         // UV를 넣은 메시만 (S17)
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        if (uvs.Count == vertices.Count) mesh.RecalculateTangents();  // Normal Map을 읽으려면 탄젠트가 필요 (UV가 있어야 계산됨)
        mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = mesh;

        ApplyMaterial();
    }

    protected int AddVertex(Vector3 v)
    {
        vertices.Add(v);
        return vertices.Count - 1;
    }

    protected int AddVertex(Vector3 v, Color c)
    {
        vertices.Add(v);
        colors.Add(c);
        return vertices.Count - 1;
    }

    // 방금 넣은 정점의 UV (정점마다 한 번씩, 순서대로)
    protected void AddUV(float u, float v) { uvs.Add(new Vector2(u, v)); }

    protected void AddTriangle(int a, int b, int c)
    {
        triangles.Add(a);
        triangles.Add(b);
        triangles.Add(c);
    }

    // (rows+1) x (cols+1) 격자로 놓인 정점을 사각형(삼각형 2개)으로 이음 — S23 bilinear patch의 "점 잇기"와 같음
    // flip = true면 반대쪽 면을 보게 함
    protected void AddGrid(int start, int cols, int rows, bool flip)
    {
        int rowLength = cols + 1;
        for (int j = 0; j < rows; j++)
        {
            for (int i = 0; i < cols; i++)
            {
                int a = start + j * rowLength + i;   // 왼쪽 아래
                int b = a + 1;                       // 오른쪽 아래
                int c = a + rowLength;               // 왼쪽 위
                int d = c + 1;                       // 오른쪽 위
                if (!flip) { AddTriangle(a, c, b); AddTriangle(b, c, d); }
                else       { AddTriangle(a, b, c); AddTriangle(b, d, c); }
            }
        }
    }

    void ApplyMaterial()
    {
        var meshRenderer = GetComponent<MeshRenderer>();
        if (material != null)
        {
            meshRenderer.sharedMaterial = material;
            return;
        }
        if (autoMaterial == null)
        {
            Shader toon = Shader.Find("CG/Final_Toon");
            autoMaterial = new Material(toon != null ? toon : Shader.Find("Universal Render Pipeline/Lit"));
            autoMaterial.hideFlags = HideFlags.DontSave;
        }
        autoMaterial.SetColor("_BaseColor", baseColor);
        meshRenderer.sharedMaterial = autoMaterial;
    }
}
