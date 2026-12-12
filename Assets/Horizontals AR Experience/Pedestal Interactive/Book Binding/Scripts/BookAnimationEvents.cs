//Script for handling animation events during the animations of the book opening and closing.

using UnityEngine;

public sealed class BookAnimationEvents : MonoBehaviour
{
    [SerializeField] private BookInteractionManager book;

    //called by an animation event when the book has finished opening
    public void OnBookOpeningComplete()
    {
        book.OnBookOpeningComplete();
    }

    //called by an animation event when the book has finished closing
    public void OnBookClosingComplete()
    {
        book.OnBookClosingComplete();
    }
}
