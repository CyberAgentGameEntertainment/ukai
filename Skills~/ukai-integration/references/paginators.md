# Writing the Paginator of a Pageable Component

Covers the harness of a game title's own pageable or scrollable UI component (scroller, infinite scroll, carousel, paged dialog): a Paginator, which lets replay bring a target that is out of view into view.

Out of scope:

- The harness of a component that is operated directly — see [custom-ui-elements.md](custom-ui-elements.md)

## How Ukai uses a Paginator

- **At capture**, an action records the nearest ancestor of its target that is pageable, in its `paginator` key.
  An ancestor is pageable when it is active, and has an enabled component that a Paginator is registered for.
- **At replay**, the action rents the Paginator of that component, moves to the first page, and looks for the target page by page until it is found and reachable.

Both sides pick the Paginator from `Config.PaginatorPool`, by **exact match** of the component type.
`ScrollRect` and `Scrollbar` are registered by default, so these need a Paginator of the title's own:

| Component                                                     | Why                                                                         |
|---------------------------------------------------------------|-----------------------------------------------------------------------------|
| A subclass of `ScrollRect`                                    | The exact match excludes subclasses                                         |
| The title's own scroller, not built on `ScrollRect`           | No Paginator knows how to move it                                           |
| An infinite scroll that creates or recycles cells as it moves | The target does not exist until its position is reached                     |
| A carousel, or a dialog with pages                            | The target is on a page that is not shown                                   |

Without one, a target that is out of view at replay fails with "not reachable", or is never found.

All actions use it, built-in ones included: a uGUI `Button` inside the title's own scroller needs only the Paginator, no other harness.

## Implementing

Implement `IPaginator<TComponent>` of test-helper.ui (`TestHelper.UI.Paginators`), with the pageable component type as `TComponent`.
The assembly definition needs the `UniTask` and `TestHelper.UI` references.

| Member            | Contract                                                                                                              |
|-------------------|-----------------------------------------------------------------------------------------------------------------------|
| `TargetComponent` | Setter: accepts the component to control, or `null`; resets the state tied to the previous one, since instances are pooled; throws `ArgumentException` for another type |
| `ResetAsync`      | Moves to the first page                                                                                               |
| `NextPageAsync`   | Moves one page forward and returns `true`; returns `false` at the end, or when the position cannot advance            |
| `HasNextPage`     | Returns whether a next page exists                                                                                    |

- A scrolling component advances by the size of its viewport per page, so that no item is skipped.
- After moving, wait until the component has laid out the new page (a frame, or the end of its loading), so that the finder sees the items of that page.
- **`NextPageAsync` must eventually return `false`**: the finder loops on its return value.
- The pool creates the instance by reflection: keep exactly one public constructor whose parameters all have default values, and put `[Preserve]` on it.

```csharp
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TestHelper.UI.Paginators;
using UnityEngine;
using UnityEngine.Scripting;

// MyCarousel is the game title's component, with PageCount and ShowPage(int)
public class MyCarouselPaginator : IPaginator<MyCarousel>
{
    private MyCarousel _carousel;
    private int _page;

    [Preserve]
    public MyCarouselPaginator()
    {
    }

    public MonoBehaviour TargetComponent
    {
        set
        {
            var carousel = value as MyCarousel;
            if (value && !carousel)
            {
                throw new ArgumentException($"TargetComponent must be a MyCarousel, but was {value.GetType().Name}.",
                    nameof(value));
            }

            _carousel = carousel;
            _page = 0;
        }
    }

    public async UniTask ResetAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfTargetComponentNotSet();
        _page = 0;
        _carousel.ShowPage(_page);
        await UniTask.Yield(cancellationToken); // Until the page is laid out
    }

    public async UniTask<bool> NextPageAsync(CancellationToken cancellationToken = default)
    {
        if (!HasNextPage())
        {
            return false;
        }

        _page++;
        _carousel.ShowPage(_page);
        await UniTask.Yield(cancellationToken);
        return true;
    }

    public bool HasNextPage()
    {
        ThrowIfTargetComponentNotSet();
        return _page < _carousel.PageCount - 1;
    }

    private void ThrowIfTargetComponentNotSet()
    {
        if (!_carousel)
        {
            throw new InvalidOperationException("Target component is not set.");
        }
    }
}
```

For a full model of a scrolling Paginator, read `UguiScrollRectPaginator` in the test-helper.ui package (`Runtime/Paginators/`).

## Patterns

### Subclass of ScrollRect

Delegate to the built-in Paginator; only the type argument differs:

```csharp
public class MyScrollRectPaginator : IPaginator<MyScrollRect>
{
    private readonly UguiScrollRectPaginator _inner = new();

    [Preserve]
    public MyScrollRectPaginator()
    {
    }

    public MonoBehaviour TargetComponent
    {
        set => _inner.TargetComponent = value;
    }

    public UniTask ResetAsync(CancellationToken cancellationToken = default) => _inner.ResetAsync(cancellationToken);

    public UniTask<bool> NextPageAsync(CancellationToken cancellationToken = default) =>
        _inner.NextPageAsync(cancellationToken);

    public bool HasNextPage() => _inner.HasNextPage();
}
```

### Infinite scroll

| Kind                                                        | Where the end is                                                                                  |
|-------------------------------------------------------------|---------------------------------------------------------------------------------------------------|
| Recycles cells over a fixed list of data                    | The last item of the data; judge by the data index, since the content size may not tell           |
| Loads more data when the end is reached                     | When a load adds no item; wait for the load in `NextPageAsync` before returning                   |
| Loops: the first item follows the last                      | One lap; count the pages moved since `ResetAsync`, as the carousel example counts `_page`         |

A position the component reports never reaches an end in the last two kinds, so the Paginator keeps its own count.

### Nested pageable components

An action records only the nearest pageable ancestor.
A target in a scroller inside another scroller is paged within the inner one only, so the inner one must be in view at replay.

## Registering

Register on the one `Config` the debug menu builds; when the debug menu is not written yet, do it then:

```csharp
config.PaginatorPool.Register<MyCarouselPaginator>();
```

- Capture needs the registration as well as replay: an action records the pageable ancestor only when a Paginator is registered for it.
- When several channels capture at once, register the same Paginators on every channel's `Config`: all channels use the pool of the lowest-numbered one.
