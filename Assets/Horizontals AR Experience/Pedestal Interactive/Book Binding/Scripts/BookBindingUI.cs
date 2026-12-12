//Script that shows the book binding instructions while the player is putting the book together.
//The UI is text only, so it never blocks touches or the crosshair.

using UnityEngine;

[DisallowMultipleComponent]
public sealed class BookBindingUI : MonoBehaviour
{
    //optional, found automatically if left empty
    [SerializeField] private BookInteractionManager book;
    [SerializeField] private Canvas canvas;
    [SerializeField] private CanvasGroup panel;

    private bool visible;

    //find the book and start hidden
    private void Awake()
    {
        if (canvas == null || panel == null)
        {
            Debug.LogError("Book binding UI needs its Canvas and CanvasGroup assigned.", this);
            enabled = false;
            return;
        }

        //find the book if it wasn't assigned in the inspector
        if (book == null)
        {
            book = FindFirstObjectByType<BookInteractionManager>(FindObjectsInactive.Include);
        }

        SetVisible(false);
    }

    //show the UI only while the book is being put together
    private void LateUpdate()
    {
        //this is true from when the pedestal is confirmed until the last book part is placed
        bool assembling = book != null && book.isActiveAndEnabled && book.IsAssembling;

        //only change the UI when it needs to
        if (assembling != visible)
        {
            SetVisible(assembling);
        }
    }

    //hide the UI if this object is turned off
    private void OnDisable()
    {
        if (canvas != null && panel != null)
        {
            SetVisible(false);
        }
    }

    //show or hide the instructions
    private void SetVisible(bool show)
    {
        visible = show;
        canvas.enabled = show;

        if (show)
        {
            panel.alpha = 1f;
        }
        else
        {
            panel.alpha = 0f;
        }

        //the UI is text only, so it never takes touches away from the experience
        panel.blocksRaycasts = false;
        panel.interactable = false;
    }
}
