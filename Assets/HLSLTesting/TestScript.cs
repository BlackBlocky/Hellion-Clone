using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TestScript : MonoBehaviour
{
    public ComputeShader shader;


    void Start()
    {
        int[] ints = new int[1000];
        for (int i = 0; i < 1000; i++)
        {
            ints[i] = i + 1;
        }

        ComputeBuffer intsBuffer = new ComputeBuffer(ints.Length, sizeof(int));
        intsBuffer.SetData(ints);

        shader.SetBuffer(0, "ints", intsBuffer);
        shader.Dispatch(0, ints.Length / 10 + 1, 1, 1);

        intsBuffer.GetData(ints);
        intsBuffer.Dispose();

        foreach (int i in ints)
        {
            print(i);
        }

    }
}
