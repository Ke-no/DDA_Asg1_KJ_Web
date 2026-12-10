using UnityEngine;
using UnityEngine.UI;

public class BookController : MonoBehaviour
{
    [Header("Book Settings")]

    // Image component that displays book page
    public Image pageImage;

    // Array that stores all book pages images
    public Sprite[] pages;

    // Track which page is the user viewing
    private int currentPage = 0;

    void Start()
    {
        // Check if there are pages in array
        if (pages.Length > 0)
        {
        // Display page
            pageImage.sprite = pages[currentPage];
        }
    }
    
    // Move book to next page
    public void NextPage()
    {
        // Check if there is another page available
        if (currentPage < pages.Length - 1)
        {
            // Move to next page by + 1
            currentPage = currentPage + 1;
            // Display new page image
            pageImage.sprite = pages[currentPage];
        }
    }

    // Move book to previous page
    public void PreviousPage()
    {
        // Check if the current page is not first page
        if (currentPage > 0)
        {
            // Move to previous page by -1
            currentPage = currentPage - 1;
            // Display previous page image
            pageImage.sprite = pages[currentPage];
        }
    }
}