using System;
using UnityEngine;

public class PlayerPrefsForcer : MonoBehaviour
{
    public int labNum;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Awake()
    {
        PlayerPrefs.SetString("LabNum", Convert.ToString(labNum));
    }


    
}
