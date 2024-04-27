using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class QuadtreeTerrainGenerator : MonoBehaviour
{
    [Header("General")]
    [SerializeField] private string uniqueQuadtreeName;

    [Header("LOD")]
    [SerializeField] private float lodValue = 1.3f;
    [SerializeField] private int maxDeep = 4;

    [Header("TerrainSettings")]
    [SerializeField] private float baseSize = 200;
    [SerializeField] private int verticiesPerChunk = 256;
    [SerializeField] private Vector3 perlinStartPos = Vector3.zero;

    [Header("Sphere")]
    [SerializeField] private Vector3 sphereCenterPos = Vector3.zero;
    [SerializeField] private float distanceToSphereCenter = 80f;

    [Header("References")]
    [SerializeField] private GameObject chunkPrefab;
    [SerializeField] private Transform lodPos;

    private List<GameObject> allActiveTerrains = new List<GameObject>();
    private List<GameObject> reusedTerrains = new List<GameObject>();
    private List<GameObject> newGeneratedTerrains = new List<GameObject>();

    [Header("Debug")]
    [SerializeField] private bool generationInProgress = false;

    //List<GameObject> allCubes = new List<GameObject> ();

    struct ChunkChild
    {
        public Vector3 position;
        public float size;
        public int activeDeep;
        public ChunkChild[] childs;
    }

    public void SetupQuadtreeTerrain(string uniqueQuadtreeName, float lodValue, int maxDeep,
        float baseSize, int verticiesPerChunk, Vector3 perlinStartPos, Vector3 sphereCenterPos,
        float distanceToSphereCenter, GameObject chunkPrefab, Transform lodPos)
    {
        this.uniqueQuadtreeName = uniqueQuadtreeName;
        this.lodValue = lodValue;
        this.maxDeep = maxDeep;
        this.baseSize = baseSize;
        this.verticiesPerChunk = verticiesPerChunk;
        this.perlinStartPos = perlinStartPos;
        this.sphereCenterPos = sphereCenterPos;
        this.distanceToSphereCenter = distanceToSphereCenter;
        this.chunkPrefab = chunkPrefab;
        this.lodPos = lodPos;
    }

    void Start()
    {
        //generateQuadtree();
    }

    private void FixedUpdate()
    {
        if(!generationInProgress) generateQuadtree();
    }

    private void Update()
    {
        if(Input.GetKeyDown(KeyCode.P)) {
            if (!generationInProgress) generateQuadtree();
        }

        if(Input.GetKeyUp(KeyCode.O)) {
            reusedTerrains.Clear();
            newGeneratedTerrains.Clear();
            destroyNotResuedChunks();
        }
    }

    public void generateQuadtree()
    {
        /*
        foreach(var child in allCubes)
        {
            Destroy(child);
        }
        allCubes.Clear();
        */

        /*
        foreach(GameObject go in allActiveTerrains)
        {
            Destroy(go);
        }
        allActiveTerrains.Clear();
        */

        generationInProgress = true;

        ChunkChild baseChild = new ChunkChild();
        baseChild.position = Vector3.zero;
        baseChild.size = baseSize;
        baseChild.activeDeep = 0;

        processChilds(ref baseChild);      
        StartCoroutine(generateTerrainStep(baseChild, true));      
    }

    private void processChilds(ref ChunkChild child)
    {
        //GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
        //s.transform.position = child.position;
        //Vector3 size = Vector3.one * child.size;
        //size.y /= 100;
        //s.transform.localScale = size;
        //s.transform.Translate(0, -s.transform.localScale.y * 3, 0);
        //s.name = child.activeDeep.ToString();
        //allCubes.Add(s);

        if (child.activeDeep >= maxDeep) return;

        if (newChildsNeeded(child.size, child.position))
        {
            child.childs = new ChunkChild[4];

            for (int i = 0; i < 4; i++)
            {
                child.childs[i].activeDeep = child.activeDeep + 1;
                child.childs[i].size = child.size / 2;

                switch(i)
                {
                    case 0:
                        child.childs[0].position = new Vector3(child.position.x + child.size / 4, child.position.y, child.position.z + child.size / 4);
                        break;
                    case 1:
                        child.childs[1].position = new Vector3(child.position.x + child.size / 4, child.position.y, child.position.z - child.size / 4);
                        break;
                    case 2:
                        child.childs[2].position = new Vector3(child.position.x - child.size / 4, child.position.y, child.position.z + child.size / 4);
                        break;
                    case 3:
                        child.childs[3].position = new Vector3(child.position.x - child.size / 4, child.position.y, child.position.z - child.size / 4);
                        break;
                }

                processChilds(ref child.childs[i]);
            }
        }
    }

    private bool newChildsNeeded(float activeChildSize, Vector3 childPos)
    {
        float distanceToLODPos = Vector3.Distance(lodPos.position, childPos);
        float maxDistance = activeChildSize * lodValue;

        if (distanceToLODPos < maxDistance) return true; // Create new Childs
        return false;
    }

    private IEnumerator generateTerrainStep(ChunkChild activeChild, bool startMethod)
    {
        if (activeChild.childs == null)
        {
            spawnTerrain(ref activeChild);
            yield return new WaitForEndOfFrame();
        }
        else
        {
            for (int child = 0; child < activeChild.childs.Length; child++)
            {
                if (activeChild.childs[child].childs != null)
                {
                    yield return StartCoroutine(generateTerrainStep(activeChild.childs[child], false));
                }
                else if(checkChunkCanResued(generateChunkName(ref activeChild.childs[child]), true) == false)
                {
                    yield return StartCoroutine(generateTerrainStep(activeChild.childs[child], false));
                }
            }
        }

        if (startMethod)
        {
            destroyNotResuedChunks();
            generationInProgress = false;
            print("done");
        }
    }

    private string generateChunkName(ref ChunkChild chunk)
    {
        return uniqueQuadtreeName + ":: Chunk - x:" + chunk.position.x + " z:" + chunk.position.z + " size:" + chunk.size;
    }

    private void spawnTerrain(ref ChunkChild childToSpawn)
    {
        float neededSize = childToSpawn.size / ((float)verticiesPerChunk - 1);

        string newChunkName = generateChunkName(ref childToSpawn);

        //if (checkChunkCanResued(newChunkName, true) == false)
        //{

        Vector3 perlinPos = childToSpawn.position + perlinStartPos -
            new Vector3(childToSpawn.size / 2, 0, childToSpawn.size / 2) +
            new Vector3(baseSize / 2, 0, baseSize / 2);
        Vector3 chunkSphereCenterPos = -childToSpawn.position + sphereCenterPos;

        GameObject s = Instantiate(chunkPrefab);     
        s.transform.parent = transform;
        s.transform.localRotation = Quaternion.Euler(0, 0, 0);

        Vector3 spawnPos = childToSpawn.position - new Vector3(childToSpawn.size / 2, 0, childToSpawn.size / 2);
        s.transform.Translate(spawnPos.x, 0, spawnPos.z);
        s.transform.Translate(0, -s.transform.localPosition.y, 0);

        //s.transform.position = childToSpawn.position - new Vector3(childToSpawn.size / 2, 0, childToSpawn.size / 2);
        s.GetComponent<ChunkGenerator>().SetupChunk(neededSize, verticiesPerChunk, perlinPos, chunkSphereCenterPos, distanceToSphereCenter);
        s.GetComponent<ChunkGenerator>().startGenerator();

        s.name = newChunkName;      

        allActiveTerrains.Add(s);
        newGeneratedTerrains.Add(s);
        //}      
    }

    private bool checkChunkCanResued(string chunkName, bool addToResuedList)
    {
        bool canResued = false;
        foreach(GameObject activeChunk in allActiveTerrains)
        {
            if (activeChunk.name == chunkName)
            {
                canResued = true;
                if(addToResuedList) reusedTerrains.Add(activeChunk);
                break;
            }         
        }       

        return canResued;
    }

    private void destroyNotResuedChunks()
    {
        List<GameObject> destroiedTerrains = new List<GameObject>();

        for (int chunk = 0; chunk < allActiveTerrains.Count; chunk++)
        {
            if (reusedTerrains.Contains(allActiveTerrains[chunk]) == false &&
                newGeneratedTerrains.Contains(allActiveTerrains[chunk]) == false)
            {
                destroiedTerrains.Add(allActiveTerrains[chunk]);
            }
        }

        foreach(GameObject chunk in destroiedTerrains)
        {
            allActiveTerrains.Remove(chunk);
            Destroy(chunk);
        }
        destroiedTerrains.Clear();

        reusedTerrains.Clear();
        newGeneratedTerrains.Clear();
    }

}
