using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Freecam : MonoBehaviour
{
    public float speed = 12f;
    public float turnSpeed = 400f;

    void Update()
    {
        Cursor.lockState = CursorLockMode.Locked;

        Vector2 mouseDire = Vector2.zero;
        mouseDire.x = Input.GetAxis("Mouse X");
        mouseDire.y = Input.GetAxis("Mouse Y");
        mouseDire.Normalize();

        mouseDire = mouseDire * turnSpeed * Time.deltaTime;
        transform.Rotate(-mouseDire.y, mouseDire.x, 0);

        transform.Translate(0, 0, Time.deltaTime * speed * Input.GetAxis("Vertical"));

    }

}
