using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChunkGenerator : MonoBehaviour
{
    [Header("Planet Settings")]
    [SerializeField] private int verticiesPerRow = 64;
    [SerializeField] private float verticiesDistance = 0.5f;

    [Header("Sphere")]
    [SerializeField] private Vector3 sphereCenterPos = Vector3.zero;
    [SerializeField] private float distanceToSphereCenter = 80f;
    [SerializeField] private bool toSphere = true;

    [Header("Shape Settings")]
    [SerializeField] private NoiseLayer[] noiseLayers;
    [SerializeField] private Vector3 noisePos;

    [Header("Colors")]
    [SerializeField] private float minHeight;
    [SerializeField] private float maxHeight;
    [SerializeField] private Gradient colorGradient;

    [Header("References")]
    [SerializeField] private GameObject myRenderObject;

    [System.Serializable]
    public struct NoiseLayer {
        public float perlinSize;
        public float perlinAmount;
        public AnimationCurve curve;
    }

    private void FixedUpdate()
    {
        //startGenerator();
    }



    void Start()
    {
        startGenerator();
    }

    public void SetupChunk(float verticiyDistance, int verticiesPerRow, Vector3 noisePos, Vector3 sphereCenterPos, float distanceToSphereCenter)
    {
        this.verticiesDistance = verticiyDistance;
        this.verticiesPerRow = verticiesPerRow;
        this.noisePos = noisePos;
        this.sphereCenterPos = sphereCenterPos;
        this.distanceToSphereCenter = distanceToSphereCenter;
    }

    public void startGenerator()
    {
        Vector3[] verticies = generateVerticies();


        applyPerlinNoise(ref verticies, noisePos);
        Color[] colors = applyColor(ref verticies);

        if(toSphere) turnToSphere(ref verticies);

        int[] triangles = generateTriangles(ref verticies);


        myRenderObject.GetComponent<MeshFilter>().mesh = generateMesh(ref verticies, ref triangles, ref colors);
    }

    private Vector3[] generateVerticies()
    {
        Vector3[] verticies = new Vector3[verticiesPerRow * verticiesPerRow];

        int activeIndex = 0;
        for (int x = 0; x < verticiesPerRow; x++)
        {
            for(int z = 0; z < verticiesPerRow; z++)
            {
                verticies[activeIndex] = new Vector3(x * verticiesDistance, 0, z * verticiesDistance);
                activeIndex++;
            }
        }

        return verticies;
    }

    private int[] generateTriangles(ref Vector3[] verticies)
    {
        int[] triangles = new int[(verticies.Length - verticiesPerRow - 1) * 6];

        int activeIndex = 0;
        for (int v = 0; v < verticies.Length - verticiesPerRow - 1; v++)
        {
            if ((v + 1) % verticiesPerRow == 0) continue; // Last Vert on Row to up

            triangles[activeIndex] = v + 1;
            triangles[activeIndex+1] = v + verticiesPerRow;
            triangles[activeIndex+2] = v;

            triangles[activeIndex+3] = v + 1;
            triangles[activeIndex+4] = v + verticiesPerRow + 1;
            triangles[activeIndex+5] = v + verticiesPerRow;

            activeIndex += 6;
        }

        return triangles;
    }

    private void applyPerlinNoise(ref Vector3[] verticies, Vector3 offsetPos)
    {
        foreach(NoiseLayer activeLayer in noiseLayers)
        {
            for (int v = 0; v < verticies.Length; v++)
            {
                float localSpaceX = (float)((int)(v / verticiesPerRow)) * verticiesDistance + offsetPos.x + 0.001f;
                float localSpaceZ = (float)(v % verticiesPerRow) * verticiesDistance + offsetPos.z + 0.001f;

                verticies[v].y += activeLayer.curve.Evaluate(Mathf.PerlinNoise(localSpaceX * activeLayer.perlinSize, localSpaceZ * activeLayer.perlinSize)) * activeLayer.perlinAmount;
            }
        }
    }

    private Color[] applyColor(ref Vector3[] verticies)
    {
        Color[] colors = new Color[verticies.Length];

        for(int v = 0; v < verticies.Length; v++)
        {
            float activeColorValue = Mathf.InverseLerp(minHeight, maxHeight, verticies[v].y);
            colors[v] = colorGradient.Evaluate(activeColorValue);
        }

        return colors;
    }

    private void turnToSphere(ref Vector3[] verticies)
    {
        for (int v = 0; v < verticies.Length; v++)
        {
            float localSpaceX = (float)((int)(v / verticiesPerRow)) * verticiesDistance - ((verticiesPerRow * verticiesDistance) / 2);
            float localSpaceY = verticies[v].y; 
            //float localSpaceY = 0; // Ignore Noise Changes
            float localSpaceZ = (float)(v % verticiesPerRow) * verticiesDistance - ((verticiesPerRow * verticiesDistance) / 2);

            Vector3 vertLocalPos = new Vector3(localSpaceX, localSpaceY, localSpaceZ);
            float distanceToCenter = Vector3.Distance(vertLocalPos, sphereCenterPos);
            Vector3 direToCenter = (sphereCenterPos - vertLocalPos).normalized;

            float distanceNeededToTravel = distanceToCenter - this.distanceToSphereCenter;
            verticies[v] = verticies[v] + direToCenter * distanceNeededToTravel;

            // Move it back by the y height, so the noise comes back
            verticies[v] = verticies[v] + -direToCenter * localSpaceY;

        }
    }

    private Mesh generateMesh(ref Vector3[] verticies, ref int[] triangles, ref Color[] colors)
    {
        Mesh mesh = new Mesh();

        // Without the limit is at 256 verticies
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        mesh.vertices = verticies;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();

        return mesh;
    }

}
