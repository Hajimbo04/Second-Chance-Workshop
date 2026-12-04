using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// One runtime mesh per renderer. Source mesh assets are never modified.
// Vertex alpha is the persistent cleaning mask (0=untouched, 1=clean).
public sealed class LocalDirtSurface : IDisposable
{
    public readonly Renderer Renderer;
    private readonly MeshFilter filter;
    private readonly Mesh original;
    private readonly Mesh mesh;
    private readonly List<Vector3> positions = new List<Vector3>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<Vector4> tangents = new List<Vector4>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<Vector4> paintData = new List<Vector4>();
    private readonly List<float> paintWeights = new List<float>();
    public float PaintArea { get; private set; }
    public float PaintedArea
    {
        get { float sum=0;for(int i=0;i<paintData.Count;i++)sum+=paintWeights[i]*paintData[i].w;return sum; }
    }
    private readonly List<float> weights = new List<float>();
    private readonly List<int> materialSlots = new List<int>();
    private readonly int[] triangles;
    private readonly Vector3[] rayVertices;
    private readonly int[] rayTriangles;
    private float[] strokeDeposits;
    private bool sprayStrokeActive;
    private bool pendingPaintUpload;
    private bool pendingColorUpload;

    public void FlushCleanUpload()
    {
        if (pendingColorUpload)
        {
            mesh.SetColors(colors);
            pendingColorUpload = false;
        }
    }

    public void BeginSprayStroke()
    {
        if(strokeDeposits==null)strokeDeposits=new float[positions.Count];
        Array.Clear(strokeDeposits,0,strokeDeposits.Length);
        sprayStrokeActive=true;
    }
    public void EndSprayStroke()
    {
        sprayStrokeActive=false;
        if(pendingPaintUpload)mesh.SetUVs(2,paintData);
        pendingPaintUpload=false;
    }
    private float totalWeight;
    private float remainingWeight;
    public float TotalWeight => totalWeight;
    public float RemainingWeight => Mathf.Max(0f, remainingWeight);

    public LocalDirtSurface(Renderer renderer, int subdivisions)
    {
        Renderer=renderer;
        filter=renderer.GetComponent<MeshFilter>();
        if(filter==null || filter.sharedMesh==null || !filter.sharedMesh.isReadable)
            throw new InvalidOperationException("Local cleaning requires a readable MeshFilter mesh. Enable Read/Write on imported models.");
        original=filter.sharedMesh;
        var vertices=original.vertices;
        rayVertices=vertices;
        rayTriangles=original.triangles;
        var ns=original.normals;
        var uv=original.uv;
        var ts=original.tangents;
        int triangleCount=original.triangles.Length/3;
        // Bound runtime memory & CPU cost on detailed imported models; low-poly primitives still get full subdivision.
        int steps=Mathf.Clamp(subdivisions,1,24);
        steps=Mathf.Min(steps,Mathf.Max(1,Mathf.FloorToInt(Mathf.Sqrt(36000f/Mathf.Max(1,triangleCount*3)))));
        var submeshes=new List<int[]>();
        var all=new List<int>();
        for(int slot=0;slot<original.subMeshCount;slot++)
        {
            if(original.GetTopology(slot)!=MeshTopology.Triangles)
                throw new InvalidOperationException("Local cleaning supports triangle meshes only.");
            int[] indices=original.GetTriangles(slot);
            var output=new List<int>();
            for(int k=0;k<indices.Length;k+=3)
            {
                int ia=indices[k],ib=indices[k+1],ic=indices[k+2];
                Vector3 a=vertices[ia],b=vertices[ib],c=vertices[ic];
                Vector3 face=Vector3.Cross(b-a,c-a).normalized;
                for(int x=0;x<steps;x++)
                for(int y=0;y<steps-x;y++)
                {
                    AddTriangle(x,y,x+1,y,x,y+1);
                    if(x+y<steps-1) AddTriangle(x+1,y,x+1,y+1,x,y+1);
                }
                void AddTriangle(int x0,int y0,int x1,int y1,int x2,int y2)
                {
                    int start=positions.Count;
                    AddVertex(x0,y0); AddVertex(x1,y1); AddVertex(x2,y2);
                    Vector3 wa=renderer.transform.TransformPoint(positions[start]);
                    Vector3 wb=renderer.transform.TransformPoint(positions[start+1]);
                    Vector3 wc=renderer.transform.TransformPoint(positions[start+2]);
                    float area=Vector3.Cross(wb-wa,wc-wa).magnitude/6f;
                    for(int n=start;n<start+3;n++) {weights.Add(area);output.Add(n);all.Add(n);}
                }
                void AddVertex(int x,int y)
                {
                    float v=(float)x/steps,w=(float)y/steps,u=1-v-w;
                    positions.Add(a*u+b*v+c*w);
                    normals.Add(ns.Length==vertices.Length?(ns[ia]*u+ns[ib]*v+ns[ic]*w).normalized:face);
                    uvs.Add(uv.Length==vertices.Length?uv[ia]*u+uv[ib]*v+uv[ic]*w:Vector2.zero);
                    tangents.Add(ts.Length==vertices.Length?ts[ia]*u+ts[ib]*v+ts[ic]*w:new Vector4(1,0,0,1));
                    colors.Add(new Color(1,1,1,0));
                    materialSlots.Add(slot);
                    paintData.Add(Vector4.zero);
                }
            }
            submeshes.Add(output.ToArray());
        }
        triangles=all.ToArray();
        mesh=new Mesh {name=original.name+" (Local Cleaning)",indexFormat=IndexFormat.UInt32};
        mesh.MarkDynamic();
        mesh.SetVertices(positions);mesh.SetNormals(normals);mesh.SetUVs(0,uvs);mesh.SetTangents(tangents);mesh.SetColors(colors);
        mesh.subMeshCount=submeshes.Count;
        for(int i=0;i<submeshes.Count;i++)mesh.SetTriangles(submeshes[i],i);
        mesh.SetUVs(2,paintData);
        mesh.RecalculateBounds();filter.sharedMesh=mesh;
        Material[] materials=Renderer.sharedMaterials;
        for(int i=0;i<weights.Count;i++)
        {
            int slot=materialSlots[i];
            float area=slot<materials.Length && materials[slot]!=null && materials[slot].HasProperty("_DirtAmount") ? weights[i] : 0;
            paintWeights.Add(area);PaintArea+=area;
        }
    }

    // Snapshot the initial visible dirt; wiping will change only the vertex mask.
    public void Begin(float dirtAmount)
    {
        Material[] mats=Renderer.sharedMaterials;
        totalWeight=0;
        // Geometry areas are recomputed so repeated resets do not multiply old dirt weights.
        for(int k=0;k<positions.Count;k+=3)
        {
            float area=Vector3.Cross(Renderer.transform.TransformVector(positions[k+1]-positions[k]),
                                     Renderer.transform.TransformVector(positions[k+2]-positions[k])).magnitude/6f;
            for(int j=k;j<k+3;j++)
            {
                int slot=materialSlots[j];
                Material m=slot<mats.Length?mats[slot]:null;
                float mask=m!=null && m.HasProperty("_DirtAmount") ? DirtMask(positions[j],dirtAmount,m):0;
                weights[j]=area*mask;
                totalWeight+=weights[j];
                colors[j]=new Color(1,1,1,0);
            }
        }
        remainingWeight = totalWeight;
        pendingColorUpload = false;
        mesh.SetColors(colors);
    }

    public bool Raycast(Ray ray, out Vector3 point, out Vector3 normal, out float distance)
    {
        point=normal=Vector3.zero; distance=float.PositiveInfinity;
        if(Renderer==null || !Renderer.enabled || !Renderer.gameObject.activeInHierarchy)return false;
        if(!Renderer.bounds.IntersectRay(ray))return false;
        Transform tr = Renderer.transform;
        Vector3 origin=tr.InverseTransformPoint(ray.origin);
        Vector3 direction=tr.InverseTransformVector(ray.direction);
        Vector3 bestLocalNormal = Vector3.zero;
        bool found=false;
        for(int k=0;k<rayTriangles.Length;k+=3)
        {
            Vector3 a=rayVertices[rayTriangles[k]], e1=rayVertices[rayTriangles[k+1]]-a,e2=rayVertices[rayTriangles[k+2]]-a;
            Vector3 p=Vector3.Cross(direction,e2);
            float det=Vector3.Dot(e1,p);
            if(Mathf.Abs(det)<1e-8f)continue;
            float inv=1/det;
            Vector3 t=origin-a;
            float u=Vector3.Dot(t,p)*inv;
            if(u<0 || u>1)continue;
            Vector3 q=Vector3.Cross(t,e1);
            float v=Vector3.Dot(direction,q)*inv;
            if(v<0 || u+v>1)continue;
            float d=Vector3.Dot(e2,q)*inv;
            if(d<0 || d>=distance)continue;
            distance=d;
            bestLocalNormal=Vector3.Cross(e1,e2);
            found=true;
        }
        if (found)
        {
            point=ray.GetPoint(distance);
            normal=tr.localToWorldMatrix.inverse.transpose.MultiplyVector(bestLocalNormal).normalized;
            if(Vector3.Dot(normal,ray.direction)>0)normal=-normal;
        }
        return found;
    }

    public void Paint(Vector3 point,Vector3 normal,float radius,float strength,float depth, bool coating=false, Color paintColor=default, bool deferUpload=false)
    {
        Transform tr = Renderer.transform;
        Matrix4x4 transform=tr.localToWorldMatrix;
        Matrix4x4 worldToLocal=tr.worldToLocalMatrix;
        Matrix4x4 normalTransform=worldToLocal.transpose;

        // Exact local-space AABB around the world-space brush sphere to fast-reject ~95% of vertices
        Vector3 localPoint = worldToLocal.MultiplyPoint3x4(point);
        float maxExtent = Mathf.Max(radius, depth);
        float extX = maxExtent * new Vector3(worldToLocal.m00, worldToLocal.m01, worldToLocal.m02).magnitude;
        float extY = maxExtent * new Vector3(worldToLocal.m10, worldToLocal.m11, worldToLocal.m12).magnitude;
        float extZ = maxExtent * new Vector3(worldToLocal.m20, worldToLocal.m21, worldToLocal.m22).magnitude;
        float radiusSqr = radius * radius;
        float invRadius = 1f / radius;

        bool changed=false;
        for(int i=0;i<positions.Count;i++)
        {
            Vector3 pos = positions[i];
            if(Mathf.Abs(pos.x-localPoint.x)>extX ||
               Mathf.Abs(pos.y-localPoint.y)>extY ||
               Mathf.Abs(pos.z-localPoint.z)>extZ) continue;

            Vector3 offset=transform.MultiplyPoint3x4(pos)-point;
            float along=Vector3.Dot(offset,normal);
            if(Mathf.Abs(along)>depth)continue;
            Vector3 planar = offset-normal*along;
            float planarSqr = planar.sqrMagnitude;
            if(planarSqr>=radiusSqr)continue;
            if(Vector3.Dot(normalTransform.MultiplyVector(normals[i]).normalized,normal)<.25f)continue;
            float r=Mathf.Sqrt(planarSqr)*invRadius;
            float falloff=1-Mathf.SmoothStep(.55f,1f,r);
            if(coating)
            {
                if(paintWeights[i]<=0)continue;
                Vector4 old=paintData[i];
                float deposit=Mathf.Clamp01(strength*falloff);
                if(sprayStrokeActive)
                {
                    float priorDeposit=strokeDeposits[i];
                    strokeDeposits[i]=Mathf.Max(priorDeposit,deposit);
                    deposit=Mathf.Max(0,deposit-priorDeposit);
                }
                if(deposit<=0)continue;
                Color previous=old.w>0 ? new Color(old.x/old.w,old.y/old.w,old.z/old.w,1) : paintColor;
                Color mixed=Color.Lerp(previous,paintColor,deposit);
                float coverage=Mathf.Clamp01(old.w+deposit);
                paintData[i]=new Vector4(mixed.r*coverage,mixed.g*coverage,mixed.b*coverage,coverage);
                changed=true;continue;
            }
            Color c=colors[i];float next=Mathf.Clamp01(c.a+strength*falloff);
            if(next<=c.a)continue;
            remainingWeight -= weights[i] * (next - c.a);
            c.a=next;colors[i]=c;changed=true;
        }
        if(changed)
        {
            if(coating)
            {
                if(sprayStrokeActive)pendingPaintUpload=true;
                else mesh.SetUVs(2,paintData);
            }
            else if(deferUpload) pendingColorUpload=true;
            else mesh.SetColors(colors);
        }
    }

    // Fill only the remaining coverage, retaining colors already sprayed.
    public void FinishPaint(Color color)
    {
        for(int i=0;i<paintData.Count;i++)
        {
            if(paintWeights[i]<=0)continue;
            Vector4 old=paintData[i];
            paintData[i]=new Vector4(color.r*(1-old.w)+old.x,color.g*(1-old.w)+old.y,color.b*(1-old.w)+old.z,1);
        }
        mesh.SetUVs(2,paintData);
    }

    private static float Frac(float v)=>v-Mathf.Floor(v);
    private static float Hash(Vector3 p)
    {
        p=new Vector3(Frac(p.x*.1031f),Frac(p.y*.1031f),Frac(p.z*.1031f));
        float d=Vector3.Dot(p,new Vector3(p.y,p.z,p.x)+Vector3.one*33.33f);
        p+=Vector3.one*d;return Frac((p.x+p.y)*p.z);
    }
    private static float Noise(Vector3 p)
    {
        Vector3 i=new Vector3(Mathf.Floor(p.x),Mathf.Floor(p.y),Mathf.Floor(p.z));
        Vector3 f=p-i;f=new Vector3(f.x*f.x*(3-2*f.x),f.y*f.y*(3-2*f.y),f.z*f.z*(3-2*f.z));
        return Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(Hash(i),Hash(i+Vector3.right),f.x),
                                     Mathf.Lerp(Hash(i+Vector3.up),Hash(i+new Vector3(1,1,0)),f.x),f.y),
                          Mathf.Lerp(Mathf.Lerp(Hash(i+Vector3.forward),Hash(i+new Vector3(1,0,1)),f.x),
                                     Mathf.Lerp(Hash(i+new Vector3(0,1,1)),Hash(i+Vector3.one),f.x),f.y),f.z);
    }
    private static float DirtMask(Vector3 p,float amount,Material m)
    {
        if(amount<=0)return 0;if(amount>=1)return 1;
        p=p*Mathf.Max(.001f,m.GetFloat("_NoiseScale"))+Vector3.one*m.GetFloat("_NoiseSeed");
        float n=Noise(p)*.5714286f+Noise(p*2.03f)*.2857143f+Noise(p*4.07f)*.1428571f;
        float soft=Mathf.Max(.001f,m.GetFloat("_EdgeSoftness"));
        float threshold=Mathf.Lerp(-soft,1+soft,amount);
        float t=Mathf.Clamp01((n-threshold+soft)/(2*soft));
        return 1-t*t*(3-2*t);
    }
    public void Dispose()
    {
        if(filter!=null && filter.sharedMesh==mesh)filter.sharedMesh=original;
        if(mesh!=null)
        {
            if(Application.isPlaying) UnityEngine.Object.Destroy(mesh);
            else UnityEngine.Object.DestroyImmediate(mesh);
        }
    }
}
