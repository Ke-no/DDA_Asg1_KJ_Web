//Script for handling animation events during the animations of the book opening and closing.

using UnityEngine;

public sealed class BookAnimationEvents : MonoBehaviour
{
    [SerializeField] private BookInteractionManager book;

    public void OnBookOpeningComplete() => book.OnBookOpeningComplete();

    public void OnBookClosingComplete() => book.OnBookClosingComplete();
}
