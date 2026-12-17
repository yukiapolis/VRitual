using System.Collections;
using System.Collections.Generic;
using System.Security.Permissions;
using UnityEngine;
using UnityEngine.SceneManagement;





public class SceneSwitch : MonoBehaviour
{
    // Start is called before the first frame update
    public int SceneNumber;

    void OnTriggerEnter(Collider other)
    {
        SceneManager.LoadScene(SceneNumber);
    }

}