using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
namespace GameBackground
{
    public class Parallax : MonoBehaviour
    {
        Transform cam;
        float distance;
        GameObject[] backgrounds;
        Material[] mat;
        float[] backSpeed;

        float farthestBack;
        Vector3 camStartPos;
    [Range(0.01f, 0.05f)]
    public float parallaxSpeed;

        void Start()
        {
            cam = Camera.main.transfor
            camStartPos = cam.position;
          
          int backCount = transform.childCount;
            mat = new Material[backCount];
            backSpeed = new float[backCount];
            Background=new GameObject[backCount];

            for (int i = 0; i < backCount; i++)
            {
                backgrounds[i] = transform.GetChild(i).gameObject;
                mat[i] = backgrounds[i].GetComponent<Renderer>().material;
               
            }
            BackSpeedCalculate(backCount)
        }

        void BackSpeedCalculate(int backCount)
        {
            for (int i = 0; i < backCount; i++)
            {
               if(backgrounds[i].transform.position.z-cam.position.z>farthestBack)
                {
                    farthestBack = backgrounds[i].transform.position.z - cam.position.z;

                }
            }

            for (int i = 0; i < backCount; i++)
            {
                backSpeed[i] = (backgrounds[i].transform.position.z - cam.position.z) / farthestBack;
            }
        }

        private void LateUpdate()
        {
    
                distance = cam.position.x - camStartPos.x;

                for (int i = 0; i < backgrounds.Length; i++)
                {
                    float speed=backSpeed[i] * parallaxSpeed;
                    mat[i].SetTextureOffset("Main Tex", new Vector2(distance,0)* speed);
            }
        }