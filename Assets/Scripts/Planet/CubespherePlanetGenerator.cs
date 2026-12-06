using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

public class CubespherePlanetGenerator : MonoBehaviour {
    [Header("Planet Settings")]
    [SerializeField] private int verticiesPerRow = 64;
    [SerializeField] private int planetSize;
    [SerializeField] private String planetName;
    [SerializeField] private int planetSeed;

    [Header("Sphere")]
    [SerializeField] private bool toSphere = true;

    [Header("Shape Settings")]
    [SerializeField] private NoiseLayer[] noiseLayers;
    [SerializeField] private Vector3 noisePos;

    [Header("Baking Settings")]
    [SerializeField] private int noiseCurveBakeSize = 100000;

    [Header("LOD")]
    [SerializeField] private int maxLODdepth = 2;
    [SerializeField] private float lodValue = 1.4f;
    [SerializeField] private Transform lodPos;

    [Header("Texture")]
    [SerializeField] private Material planetMaterial;
    [SerializeField] private float uvScale = 1.0f;
    [SerializeField] private Gradient terrainColorGradient;

    [Header("References")]   
    [SerializeField] private ComputeShader calcShader;

    private Vector3 sphereCenterPos;
    private float distanceToSphereCenter; // Basically the radius

    private float averagePerlinHeight;

    private String activeQuadtreeString;
    private String lastQuadtreeString;


    private List<GameObject> activeIngameChunks = new List<GameObject>();
    private List<GameObject> reusedIngameChunks = new List<GameObject>();
    private List<GameObject> inactiveChunks = new List<GameObject>();

    private bool generationInProcess = false;

    // The Height with Perlin noise and the general Sphere Radius (And for the Quadtree Check Pos offset with the Player)
    private float minPerlinHeighTotal;
    private float maxPerlinHeighTotal;

    [System.Serializable]
    public struct NoiseLayer {
        public float perlinSize;
        public float perlinAmount;
        public int octaves;
        public AnimationCurve curve;

        [SerializeField] public float[] bakedCurveData;
    }

    private struct Quadtree {
        public Vector3 localPos;
        public Chunk[] chunks;

        public static Quadtree construct(Vector3 localPos)
        {
            Quadtree quadtree = new Quadtree();
            quadtree.localPos = localPos;
            return quadtree;
        }
    }

    private struct Chunk // This Chunk is going to be used for the Quadtree Generation
    {
        public String chunkName;

        public Vector3 localPos;
        public float size;
        public int depth;

        public static Chunk construct(Vector3 clocalPos, float csize, int cdepth)
        {
            Chunk chunk = new Chunk();
            chunk.localPos = clocalPos;
            chunk.size = csize;
            chunk.depth = cdepth;
            return chunk;
        }
    }

    private struct GeneratedChunk // This Chunk is storeing generated Data
    {
        public bool generationNeeded;

        public String chunkName;
        public Vector3 localPos;
        public Vector3 quadtreeRootPos;
        public float size;

        public Vector3[] verticiesData;
        public int[] triangleData;
        public Vector2[] uvData;
        public Color[] colorData;
        
        public int sideIndex;

        public int chunkDepth;
    }

    private void FixedUpdate()
    {
        recalculateData();
        if (generationInProcess == false) StartCoroutine(startGenerator());

        if (Input.GetKey(KeyCode.R))
        {
            regeneratePlanet();
        }

    }



    void Start()
    {
        recalculateData();
        bakeNoiseLayerData();
        StartCoroutine(startGenerator());
    }

    public void regeneratePlanet()
    {
        recalculateData();
        bakeNoiseLayerData();

        processChunkMangement();
        lastQuadtreeString = "RESET";

        StartCoroutine(startGenerator());
    }

    public void recalculateData()
    {
        // Caclulate Sphere Stuff
        this.sphereCenterPos = Vector3.zero;
        this.distanceToSphereCenter = planetSize / 2;

        // Caclulate averagePerlinHeight
        float maxPerlinHeight = 0;
        float minPerlinHeight = 0;
        foreach (NoiseLayer layer in noiseLayers)
        {
            if (layer.perlinAmount > 0)
            {
                maxPerlinHeight += layer.perlinAmount;
            }
            else
            {
                minPerlinHeight += layer.perlinAmount;
            }
        }

        this.averagePerlinHeight = (maxPerlinHeight + minPerlinHeight) / 2;

        // Calc max/min perlinHeight for the colorize function
        this.maxPerlinHeighTotal = maxPerlinHeight + distanceToSphereCenter;
        this.minPerlinHeighTotal = minPerlinHeight + distanceToSphereCenter;
    }

    public void bakeNoiseLayerData()
    {
        float stepSize = 1f / ((float)noiseCurveBakeSize - 1);

        for (int layer = 0; layer < noiseLayers.Length; layer++)
        {
            float activeCurvePos = 0f;

            noiseLayers[layer].bakedCurveData = new float[noiseCurveBakeSize];

            for (int i = 0; i < noiseCurveBakeSize; i++)
            {
                noiseLayers[layer].bakedCurveData[i] = noiseLayers[layer].curve.Evaluate(activeCurvePos);
                activeCurvePos += stepSize;
            }
        }

    }

    public IEnumerator startGenerator()
    {
        if (generationInProcess) yield break;
        generationInProcess = true;

        // Quadtree(s) generation
        // There will be ever 6 quadtree in the Array
        Quadtree[] quadtrees = generateQuadtrees();

        if (checkIfGenerationIsNeeded() == false)
        {
            generationInProcess = false;
            yield break;
        }
        print(activeQuadtreeString);

        int chunksAmount = 0;
        foreach (Quadtree quadtree in quadtrees)
        {
            chunksAmount += quadtree.chunks.Length;
        }

        // Setting up the Chunks that needed to be generated
        GeneratedChunk[] generatedChunksData = setupGeneratedChunksArray(ref quadtrees, chunksAmount);

        // Generation of the Planet
        yield return new WaitForEndOfFrame();
        generateVerticies(ref generatedChunksData);

        yield return new WaitForEndOfFrame();
        if (toSphere) turnToSphere(ref generatedChunksData);

        yield return new WaitForEndOfFrame();
        applyNoise(ref generatedChunksData);

        yield return new WaitForEndOfFrame();
        generateTriangles(ref generatedChunksData);

        yield return new WaitForEndOfFrame();
        calculateColors(ref generatedChunksData);

        /*
        int i = 0;
        foreach (var ver in verticies) {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.transform.position = ver;
            s.transform.localScale = Vector3.one * 2f;
            s.name = "" + i;
            i++;
        }*/

        /*
        for( int j = 0; j < triangles.Length / 3; j++)
        {
            int active = j * 3;
            print(triangles[active] + " " + triangles[active + 1] + " " + triangles[active + 2]);
        }*/

        yield return new WaitForEndOfFrame();
        processChunkMangement();
        generateFinalChunks(ref generatedChunksData);

        generationInProcess = false;
    }

    private bool checkIfGenerationIsNeeded()
    {
        if (activeQuadtreeString.Equals(lastQuadtreeString) == false)
        {
            lastQuadtreeString = activeQuadtreeString;
            return true;
        }

        return false;
    }

    public Vector3 pos;
    private Quadtree[] generateQuadtrees()
    {
        // Generate Quadtrees with theis base position
        Quadtree[] quadtrees = new Quadtree[6];
        quadtrees[0] = Quadtree.construct(new Vector3(-planetSize / 2, planetSize / 2, -planetSize / 2));
        quadtrees[1] = Quadtree.construct(new Vector3(planetSize / 2, -planetSize / 2, -planetSize / 2));
        quadtrees[2] = Quadtree.construct(new Vector3(-planetSize / 2, -planetSize / 2, planetSize / 2));
        quadtrees[3] = Quadtree.construct(new Vector3(-planetSize / 2, -planetSize / 2, -planetSize / 2));
        quadtrees[4] = Quadtree.construct(new Vector3(-planetSize / 2, -planetSize / 2, -planetSize / 2));
        quadtrees[5] = Quadtree.construct(new Vector3(-planetSize / 2, -planetSize / 2, -planetSize / 2));

        String quadtreeString = ""; // This String is used to create a unique String for every Quadtree combination

        // Generate all nessessary Chunks
        for (int i = 0; i < quadtrees.Length; i++)
        {
            if (!checkIfQuadtreeChildIsNeeded(quadtrees[i].localPos + transform.position +
                getQuadtreeChunkOffset(planetSize, i), planetSize) || maxLODdepth <= 0)
            {
                quadtrees[i].chunks = new Chunk[1] { Chunk.construct(Vector3.zero, planetSize, 0) };
                continue;
            }

            Chunk[] startChunks = generateSplittedChunkChilds(Vector3.zero, planetSize / 2, 1, i);
            List<Chunk> neededChunks = new List<Chunk>();
            foreach (Chunk chunk in startChunks)
            {
                recursiveQuadtreeChildGenerator(chunk, ref neededChunks, quadtrees[i].localPos + transform.position, i, ref quadtreeString);
            }

            quadtrees[i].chunks = neededChunks.ToArray();
        }

        activeQuadtreeString = quadtreeString;
        return quadtrees;
    }
    private void recursiveQuadtreeChildGenerator(Chunk activeChunk, ref List<Chunk> neededChunks, Vector3 worldRootPos, int sideIndex, ref String quadtreeString)
    {
        bool newChunksNeeded = checkIfQuadtreeChildIsNeeded(activeChunk.localPos + worldRootPos +
            getQuadtreeChunkOffset(activeChunk.size, sideIndex),
            activeChunk.size);

        if (!newChunksNeeded || activeChunk.depth >= maxLODdepth) {
            String activeChunkName = planetName + "#" + sideIndex + "x:" + activeChunk.localPos.x + "y:" + activeChunk.localPos.y + "z:" + activeChunk.localPos.z + "s:" + activeChunk.size;
            activeChunk.chunkName = activeChunkName;
            quadtreeString += activeChunkName;

            neededChunks.Add(activeChunk);
            return;
        }

        Chunk[] childChunks = generateSplittedChunkChilds(activeChunk.localPos, activeChunk.size / 2, activeChunk.depth + 1, sideIndex);
        foreach (Chunk chunk in childChunks)
        {
            recursiveQuadtreeChildGenerator(chunk, ref neededChunks, worldRootPos, sideIndex, ref quadtreeString);
        }
    }
    private bool checkIfQuadtreeChildIsNeeded(Vector3 checkPos, float checkSize)
    {
        float splitDistance = (checkSize / 2) * lodValue;
        float distanceToCheckPos = 0;

        if (toSphere) {
            distanceToCheckPos = Vector3.Distance(convertQuadtreeCheckPosToSpherespace(checkPos), lodPos.position);
            //GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            //s.transform.position = convertQuadtreeCheckPosToSpherespace(checkPos);
            //s.transform.localScale *= 100;
        }
        else {
            distanceToCheckPos = Vector3.Distance(checkPos, lodPos.position);
            //GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            //s.transform.position = checkPos;
        }

        return (distanceToCheckPos <= splitDistance);
    }
    private Chunk[] generateSplittedChunkChilds(Vector3 rootPos, float childSize, int childDepth, int sideIndex)
    {
        Chunk[] chunks = new Chunk[4];
        switch (sideIndex)
        {
            case 0:
            case 5:
                chunks[0] = Chunk.construct(rootPos, childSize, childDepth);
                chunks[1] = Chunk.construct(rootPos + new Vector3(childSize, 0, 0), childSize, childDepth);
                chunks[2] = Chunk.construct(rootPos + new Vector3(0, 0, childSize), childSize, childDepth);
                chunks[3] = Chunk.construct(rootPos + new Vector3(childSize, 0, childSize), childSize, childDepth);
                return chunks;
            case 1:
            case 4:
                chunks[0] = Chunk.construct(rootPos, childSize, childDepth);
                chunks[1] = Chunk.construct(rootPos + new Vector3(0, childSize, 0), childSize, childDepth);
                chunks[2] = Chunk.construct(rootPos + new Vector3(0, 0, childSize), childSize, childDepth);
                chunks[3] = Chunk.construct(rootPos + new Vector3(0, childSize, childSize), childSize, childDepth);
                return chunks;
            case 2:
            case 3:
                chunks[0] = Chunk.construct(rootPos, childSize, childDepth);
                chunks[1] = Chunk.construct(rootPos + new Vector3(childSize, 0, 0), childSize, childDepth);
                chunks[2] = Chunk.construct(rootPos + new Vector3(0, childSize, 0), childSize, childDepth);
                chunks[3] = Chunk.construct(rootPos + new Vector3(childSize, childSize, 0), childSize, childDepth);
                return chunks;
        }

        UnityEngine.Debug.LogError("Wrong sideIndex: " + sideIndex);
        return null;
    }
    private Vector3 getQuadtreeChunkOffset(float size, int sideIndex)
    {
        switch (sideIndex)
        {
            case 0:
            case 5:
                return new Vector3(size / 2, 0, size / 2);
            case 1:
            case 4:
                return new Vector3(0, size / 2, size / 2);
            case 2:
            case 3:
                return new Vector3(size / 2, size / 2, 0);
        }

        UnityEngine.Debug.LogError("Wrong sideIndex: " + sideIndex);
        return Vector3.zero;
    }
    private Vector3 convertQuadtreeCheckPosToSpherespace(Vector3 checkPos)
    {
        // This happens in world space now instead in local space in the noise generator
        // The checkPos is also in world space
        Vector3 sphereCenterPosWorldScale = sphereCenterPos + transform.position;

        // Moving the CheckPos in between max and min Perlin height, depenend where the lodPos is.
        Vector3 direToCenter = (sphereCenterPosWorldScale - checkPos).normalized;
        float lodPosDistance = Vector3.Distance(lodPos.position, sphereCenterPosWorldScale);
        if(lodPosDistance > this.maxPerlinHeighTotal) lodPosDistance = this.maxPerlinHeighTotal;
        else if(lodPosDistance < this.minPerlinHeighTotal) lodPosDistance += this.minPerlinHeighTotal;

        return sphereCenterPosWorldScale + -direToCenter * lodPosDistance;
    }


    private GeneratedChunk[] setupGeneratedChunksArray(ref Quadtree[] allQuadtrees, int chunksAmount)
    {
        GeneratedChunk[] generatedChunksData = new GeneratedChunk[chunksAmount];

        int activeIndex = 0;
        for (int i = 0; i < allQuadtrees.Length; i++)
        {
            foreach (Chunk chunk in allQuadtrees[i].chunks)
            {
                bool chunkAlreadyExists = doChunkWithNameExists(chunk.chunkName);
                if (chunkAlreadyExists) {
                    generatedChunksData[activeIndex].generationNeeded = false;
                    continue;
                }

                generatedChunksData[activeIndex].generationNeeded = true;
                generatedChunksData[activeIndex].chunkName = chunk.chunkName;
                generatedChunksData[activeIndex].localPos = chunk.localPos;
                generatedChunksData[activeIndex].verticiesData = new Vector3[verticiesPerRow * verticiesPerRow];
                generatedChunksData[activeIndex].triangleData = new int[(verticiesPerRow * verticiesPerRow - verticiesPerRow - 1) * 6];
                generatedChunksData[activeIndex].sideIndex = i;
                generatedChunksData[activeIndex].size = chunk.size;
                generatedChunksData[activeIndex].quadtreeRootPos = allQuadtrees[i].localPos;
                generatedChunksData[activeIndex].uvData = new Vector2[verticiesPerRow * verticiesPerRow];
                generatedChunksData[activeIndex].colorData = new Color[verticiesPerRow * verticiesPerRow];

                activeIndex++;
            }
        }

        return generatedChunksData;
    }
    private bool doChunkWithNameExists(String checkName)
    {
        foreach (GameObject chunk in activeIngameChunks)
        {
            if (chunk.name.Equals(checkName))
            {
                reusedIngameChunks.Add(chunk);
                return true;
            }
        }

        return false;
    }

    private void generateVerticies(ref GeneratedChunk[] generatedChunksData)
    {
        // Note: Also calculate the UVs, beacuse in one go is more performent i guess

        /*
        Vector3[] verticyOffsets = new Vector3[]
        {
            new Vector3 (-planetSize / 2, planetSize / 2, -planetSize / 2), // top
            new Vector3 (planetSize / 2, -planetSize / 2, -planetSize / 2), // x side
            new Vector3 (-planetSize / 2, -planetSize / 2, planetSize / 2), // z side
            new Vector3 (-planetSize / 2, -planetSize / 2, -planetSize / 2), // x side
            new Vector3 (-planetSize / 2, -planetSize / 2, -planetSize / 2), // z side
            new Vector3 (-planetSize / 2, -planetSize / 2, -planetSize / 2), // down
        };
        */

        foreach (GeneratedChunk generatedChunk in generatedChunksData)
        {
            if (generatedChunk.generationNeeded == false) continue;

            float verticiesDistance = (float)generatedChunk.size / ((float)verticiesPerRow - 1);

            if (generatedChunk.sideIndex == 0 || generatedChunk.sideIndex == 5) // Top and Down
            {
                int activeIndex = 0;
                for (int x = 0; x < verticiesPerRow; x++)
                {
                    for (int z = 0; z < verticiesPerRow; z++)
                    {
                        generatedChunk.verticiesData[activeIndex] = new Vector3(x * verticiesDistance, 0, z * verticiesDistance) + generatedChunk.quadtreeRootPos + generatedChunk.localPos;
                        generatedChunk.uvData[activeIndex] = new Vector2(generatedChunk.verticiesData[activeIndex].x * uvScale, generatedChunk.verticiesData[activeIndex].z * uvScale);
                        activeIndex++;
                    }
                }
            }
            else if (generatedChunk.sideIndex == 2 || generatedChunk.sideIndex == 3) // x Sides
            {
                int activeIndex = 0;
                for (int x = 0; x < verticiesPerRow; x++)
                {
                    for (int y = 0; y < verticiesPerRow; y++)
                    {
                        generatedChunk.verticiesData[activeIndex] = new Vector3(x * verticiesDistance, y * verticiesDistance, 0) + generatedChunk.quadtreeRootPos + generatedChunk.localPos;
                        generatedChunk.uvData[activeIndex] = new Vector2(generatedChunk.verticiesData[activeIndex].x * uvScale, generatedChunk.verticiesData[activeIndex].y * uvScale);
                        activeIndex++;
                    }
                }
            }
            else // z sides
            {
                int activeIndex = 0;
                for (int z = 0; z < verticiesPerRow; z++)
                {
                    for (int y = 0; y < verticiesPerRow; y++)
                    {
                        generatedChunk.verticiesData[activeIndex] = new Vector3(0, y * verticiesDistance, z * verticiesDistance) + generatedChunk.quadtreeRootPos + generatedChunk.localPos;
                        generatedChunk.uvData[activeIndex] = new Vector2(generatedChunk.verticiesData[activeIndex].y * uvScale, generatedChunk.verticiesData[activeIndex].z * uvScale);
                        activeIndex++;
                    }
                }
            }
        }
    }

    private void generateTriangles(ref GeneratedChunk[] generatedChunksData)
    {
        int verticiesPerChunk = verticiesPerRow * verticiesPerRow;

        foreach (GeneratedChunk generatedChunk in generatedChunksData)
        {
            if (generatedChunk.generationNeeded == false) continue;

            bool doClockwise = !(generatedChunk.sideIndex == 2 || generatedChunk.sideIndex == 4 || generatedChunk.sideIndex == 5);
            int activeIndex = 0;

            for (int v = 0; v < verticiesPerChunk - verticiesPerRow - 1; v++)
            {
                if ((v + 1) % verticiesPerRow == 0) continue; // Last Vert on Row to up

                if (doClockwise)
                {
                    generatedChunk.triangleData[activeIndex] = v + 1;
                    generatedChunk.triangleData[activeIndex + 1] = v + verticiesPerRow;
                    generatedChunk.triangleData[activeIndex + 2] = v;

                    generatedChunk.triangleData[activeIndex + 3] = v + 1;
                    generatedChunk.triangleData[activeIndex + 4] = v + verticiesPerRow + 1;
                    generatedChunk.triangleData[activeIndex + 5] = v + verticiesPerRow;
                }
                else
                {
                    generatedChunk.triangleData[activeIndex] = v + 1;
                    generatedChunk.triangleData[activeIndex + 1] = v;
                    generatedChunk.triangleData[activeIndex + 2] = v + verticiesPerRow;

                    generatedChunk.triangleData[activeIndex + 3] = v + 1;
                    generatedChunk.triangleData[activeIndex + 4] = v + verticiesPerRow;
                    generatedChunk.triangleData[activeIndex + 5] = v + verticiesPerRow + 1;
                }

                activeIndex += 6;
            }
        }
    }

    private void turnToSphere(ref GeneratedChunk[] generatedChunksData)
    {
        ComputeBuffer verticiesBuffer = new ComputeBuffer(verticiesPerRow * verticiesPerRow, sizeof(float) * 3);

        calcShader.SetFloat("sphereCenterX", sphereCenterPos.x);
        calcShader.SetFloat("sphereCenterY", sphereCenterPos.y);
        calcShader.SetFloat("sphereCenterZ", sphereCenterPos.z);

        foreach (GeneratedChunk generatedChunk in generatedChunksData)
        {
            if (generatedChunk.generationNeeded == false) continue;

            verticiesBuffer.SetData(generatedChunk.verticiesData);

            int index = calcShader.FindKernel("GenSphere");
            calcShader.SetBuffer(index, "verticies", verticiesBuffer);

            calcShader.SetFloat("distanceToSphereCenter", distanceToSphereCenter);

            calcShader.Dispatch(index, generatedChunk.verticiesData.Length / 100 + 1, 1, 1);

            verticiesBuffer.GetData(generatedChunk.verticiesData);
        }

        verticiesBuffer.Release();
    }

    private void applyNoise(ref GeneratedChunk[] generatedChunksData)
    {
        foreach (GeneratedChunk generatedChunk in generatedChunksData)
        {
            if (generatedChunk.generationNeeded == false) continue;

            ComputeBuffer verticiesBuffer = new ComputeBuffer(verticiesPerRow * verticiesPerRow, sizeof(float) * 3);
            ComputeBuffer noiseValuesBuffer = new ComputeBuffer(verticiesPerRow * verticiesPerRow, sizeof(float));
            ComputeBuffer bakedCurveDataBuffer = new ComputeBuffer(noiseCurveBakeSize, sizeof(float));

            calcShader.SetFloat("sphereCenterX", sphereCenterPos.x);
            calcShader.SetFloat("sphereCenterY", sphereCenterPos.y);
            calcShader.SetFloat("sphereCenterZ", sphereCenterPos.z);

            foreach (NoiseLayer layer in noiseLayers)
            {
                NoiseS3D.octaves = layer.octaves;
                NoiseS3D.seed = planetSeed;
                float[] noiseValues = NoiseS3D.NoiseArrayGPU(generatedChunk.verticiesData, layer.perlinSize);

                verticiesBuffer.SetData(generatedChunk.verticiesData);
                noiseValuesBuffer.SetData(noiseValues);
                bakedCurveDataBuffer.SetData(layer.bakedCurveData);

                int index = calcShader.FindKernel("AplNoise");

                calcShader.SetBuffer(index, "verticies", verticiesBuffer);
                calcShader.SetBuffer(index, "noiseValues", noiseValuesBuffer);
                calcShader.SetBuffer(index, "bakedCurveValues", bakedCurveDataBuffer);

                calcShader.SetFloat("noiseCurveBakeSize", (float)noiseCurveBakeSize);
                calcShader.SetFloat("noiseAmount", layer.perlinAmount);

                calcShader.Dispatch(index, generatedChunk.verticiesData.Length / 100 + 1, 1, 1);

                verticiesBuffer.GetData(generatedChunk.verticiesData);
            }

            verticiesBuffer.Release();
            noiseValuesBuffer.Release();
            bakedCurveDataBuffer.Release();
        }
    }
   
    private void generateLandscape(ref GeneratedChunk[] generatedChunksData)
    {
        // Spawns randomly landscape on verticies, if the chunk have n depth

    }

    private void calculateColors(ref GeneratedChunk[] generatedChunksData)
    {
        ComputeBuffer verticiesBuffer = new ComputeBuffer(verticiesPerRow * verticiesPerRow, sizeof(float) * 3);
        ComputeBuffer colorValuesBuffer = new ComputeBuffer(verticiesPerRow * verticiesPerRow, sizeof(float));

        float[] colorValues = new float[verticiesPerRow * verticiesPerRow];
        colorValuesBuffer.SetData(colorValues);

        calcShader.SetFloat("color_MaxDistance", maxPerlinHeighTotal);
        calcShader.SetFloat("color_MinDistance", minPerlinHeighTotal);

        calcShader.SetFloat("sphereCenterX", sphereCenterPos.x);
        calcShader.SetFloat("sphereCenterY", sphereCenterPos.y);
        calcShader.SetFloat("sphereCenterZ", sphereCenterPos.z);

        foreach (GeneratedChunk generatedChunk in generatedChunksData)
        {
            // Generate Color Values (0 to 1), using the distance from the center and the min/max distance from the noise
            if (generatedChunk.generationNeeded == false) continue;

            verticiesBuffer.SetData(generatedChunk.verticiesData);

            int index = calcShader.FindKernel("Colorize");

            calcShader.SetBuffer(index, "verticies", verticiesBuffer);
            calcShader.SetBuffer(index, "colorValues", colorValuesBuffer);

            calcShader.Dispatch(index, colorValues.Length / 100 + 1, 1, 1);

            colorValuesBuffer.GetData(colorValues);

            // Generate the Colors fomr the ColorValues with the Gradient
            for (int i = 0; i < colorValues.Length; i++)
            {
                Color activeVertexColor = terrainColorGradient.Evaluate(colorValues[i]);
                generatedChunk.colorData[i] = activeVertexColor;
            }
        }       

        verticiesBuffer.Release();
        colorValuesBuffer.Release();
    }

    private Mesh generateMesh(ref Vector3[] verticies, ref int[] triangles)
    {
        Mesh mesh = new Mesh();

        // Without the limit is at 256^2 verticies
        //mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        mesh.vertices = verticies;
        mesh.triangles = triangles;

        mesh.RecalculateNormals();

        return mesh;
    }

    private void modifyMesh(ref Mesh targetMesh, ref Vector3[] verticies, ref int[] triangles, ref Vector2[] uvs, ref Color[] colors)
    {
        targetMesh.Clear();

        // Without the limit is at 256^2 verticies
        //targetMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        targetMesh.vertices = verticies;
        targetMesh.triangles = triangles;
        targetMesh.uv = uvs;
        targetMesh.colors = colors;

        targetMesh.RecalculateNormals();
        targetMesh.RecalculateTangents();
        targetMesh.RecalculateBounds();
    }

    private void generateFinalChunks(ref GeneratedChunk[] generatedChunksData)
    {
        for (int i = 0; i < generatedChunksData.Length; i++)
        {
            if (generatedChunksData[i].generationNeeded == false) continue;

            GameObject activeChunk = getInactiveOrCreateNewChunk();
            Mesh activeChunkMesh = activeChunk.GetComponent<MeshFilter>().mesh;
            modifyMesh(ref activeChunkMesh, ref generatedChunksData[i].verticiesData, ref generatedChunksData[i].triangleData,
                ref generatedChunksData[i].uvData, ref generatedChunksData[i].colorData);

            activeChunk.name = generatedChunksData[i].chunkName;
        }
    }

    private GameObject getInactiveOrCreateNewChunk()
    {
        if(inactiveChunks.Count > 0)
        {
            GameObject happyChunk = inactiveChunks[0];
            inactiveChunks.Remove(happyChunk);
            activeIngameChunks.Add(happyChunk);

            happyChunk.SetActive(true);
            return happyChunk;
        }

        GameObject newChunk = new GameObject();
        newChunk.transform.parent = transform;
        newChunk.transform.localPosition = Vector3.zero;

        newChunk.AddComponent<MeshFilter>();
        newChunk.AddComponent<MeshRenderer>();

        newChunk.GetComponent<MeshFilter>().mesh = new Mesh();
        newChunk.GetComponent<MeshRenderer>().material = planetMaterial;

        activeIngameChunks.Add(newChunk);
        return newChunk;
    }


    private void processChunkMangement()
    {
        List<GameObject> unresuedChunks = new List<GameObject>();

        foreach (GameObject chunk in activeIngameChunks)
        {
            if(reusedIngameChunks.Contains(chunk) == false)
            {
                unresuedChunks.Add(chunk);
            }
        }

        foreach (GameObject chunk in unresuedChunks)
        {
            chunk.SetActive(false);
            inactiveChunks.Add(chunk);
            activeIngameChunks.Remove(chunk);
        }

        reusedIngameChunks.Clear();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(sphereCenterPos + transform.position, planetSize / 2 + averagePerlinHeight);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(sphereCenterPos + transform.position, minPerlinHeighTotal);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(sphereCenterPos + transform.position, maxPerlinHeighTotal);
    }

}
