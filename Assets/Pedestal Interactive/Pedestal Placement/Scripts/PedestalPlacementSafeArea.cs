using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public sealed class PedestalPlacementSafeArea : MonoBehaviour
{

    /*This script is to check for phone UI elements like home, back and tab buttons as well as camera cut outs on the screen.
    This script resizes the Canvas so that ui elements can be displayed without overlap of built-in phone UI elements.*/
    private RectTransform area;
    private Rect previousSafeArea;
    private Vector2Int previousScreenSize;

    private void OnEnable()
    {
        area = (RectTransform)transform;
        previousScreenSize = default;
        Update();
    }

    //to ensure UI is not obstructed by phone UI and camera parts.
    private void Update()
    {
        Vector2Int size = new(Screen.width, Screen.height);
        Rect safeArea = Screen.safeArea;
        if (size.x <= 0 || size.y <= 0 || (size == previousScreenSize && safeArea == previousSafeArea))
            return;

        area.anchorMin = new Vector2(safeArea.xMin / size.x, safeArea.yMin / size.y);
        area.anchorMax = new Vector2(safeArea.xMax / size.x, safeArea.yMax / size.y);
        area.offsetMin = Vector2.zero;
        area.offsetMax = Vector2.zero;
        previousSafeArea = safeArea;
        previousScreenSize = size;
    }
}
