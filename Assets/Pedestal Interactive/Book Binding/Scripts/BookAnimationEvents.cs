using UnityEngine;

public sealed class BookAnimationEvents : MonoBehaviour
{
    [SerializeField] private BookInteractionManager book;

    public void OnBookOpeningComplete() => book.OnBookOpeningComplete();

    public void OnBookClosingComplete() => book.OnBookClosingComplete();
}
