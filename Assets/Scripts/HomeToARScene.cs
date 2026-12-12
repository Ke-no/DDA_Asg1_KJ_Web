using UnityEngine;
using UnityEngine.SceneManagement;

public class HomeToARScene : MonoBehaviour
{
    //switch to the Horizontals Animation AR scene
    public void GoToHorizontalsAnimation()
    {
        SceneManager.LoadScene("Horizontals_Animation");
    }
}
