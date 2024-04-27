using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class PlanetGenerator : MonoBehaviour
{
    [Header("General")]
    [SerializeField] private string uniquePlanetName;

    [Header("Planet")]
    [SerializeField] private float planetSize;

    [Header("LOD")]
    [SerializeField] private float lodValue = 1.3f;
    [SerializeField] private int maxDeep = 4;

    [Header("TerrainSettings")]
    [SerializeField] private int verticiesPerChunk = 256;
    [SerializeField] private Vector3 perlinStartPos = Vector3.zero;

    [Header("References")]
    [SerializeField] private GameObject chunkPrefab;
    [SerializeField] private GameObject QuadtreeTerrainPrefab;
    [SerializeField] private Transform lodPos;

    private GameObject[] quadtreeTerrains = new GameObject[6];


    public void changeLODPos(Transform newLODPos)
    {
        lodPos = newLODPos;
    }


    private void Start()
    {
        generatePlanet();
    }

    private void generatePlanet()
    {
        spawnQuadtrees();
    }

    private void spawnQuadtrees()
    {
        for (int i = 0; i < 6; i++)
        {
            // Create Root
            GameObject terrainRoot = new GameObject();
            terrainRoot.transform.position = transform.position;
            terrainRoot.name = "terrainRoot_" + i;

            // Create the Quadtree
            GameObject s = Instantiate(QuadtreeTerrainPrefab);
            s.transform.position = transform.position;
            s.transform.Translate(0, planetSize / 2 * 1f, 0);

            s.transform.parent = terrainRoot.transform;
            terrainRoot.transform.parent = transform;

            Vector3 quadtreeNoiseStartPos = Vector3.zero; 

            switch (i)
            {
                case 0:
                    terrainRoot.transform.Rotate(0, 0, 0);
                    break;
                case 1:
                    terrainRoot.transform.Rotate(0, 0, -90);
                    quadtreeNoiseStartPos = new Vector3(planetSize * 3, 0, 0);
                    break;
                case 2:
                    terrainRoot.transform.Rotate(0, 0, -180);
                    break;
                case 3:
                    terrainRoot.transform.Rotate(0, 0, -270);
                    quadtreeNoiseStartPos = new Vector3(planetSize * 1, 0, 0);
                    break;
                case 4:
                    terrainRoot.transform.Rotate(90, 0, 0);
                    quadtreeNoiseStartPos = new Vector3(planetSize * 0, 0, 0);
                    break;
                case 5:
                    terrainRoot.transform.Rotate(-90, 0, 0);
                    quadtreeNoiseStartPos = new Vector3(planetSize * 2, 0, 0);
                    break;
            }

            // Setting all Setting up
            s.GetComponent<QuadtreeTerrainGenerator>().SetupQuadtreeTerrain(
                uniquePlanetName + "::quadtree" + i, lodValue, maxDeep, planetSize,
                verticiesPerChunk, quadtreeNoiseStartPos, new Vector3(0, -planetSize / 2 * 0.979f, 0), 
                planetSize, chunkPrefab, lodPos);

        }
    }

}
