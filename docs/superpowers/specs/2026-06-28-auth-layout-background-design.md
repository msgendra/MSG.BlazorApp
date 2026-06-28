# Auth Layout Background Image Design

## Overview

Add a background image with semi-transparent overlay to the Auth Layout pages (Login, Register, ForgotPassword, ResetPassword) using MudBlazor's `MudOverlay` component.

## Current State

- **AuthLayout.razor**: Simple centered layout with `MudContainer` (full viewport height)
- **Auth pages**: Each uses `MudPaper` with `Elevation="3"` for form cards
- **No existing CSS**: Only `app.css` and Bootstrap (unused)

## Design Decision

**Chosen approach**: MudOverlay with background image

**Rationale**:
- Guarantees text readability via overlay regardless of image brightness
- MudBlazor native component (no custom JS)
- Adjustable opacity for different images
- Works on all viewports without layout shifts

## Implementation

### 1. Add Background Image

Place a default image at `wwwroot/images/auth-bg.jpg`.

**Image requirements**:
- Resolution: 1920x1080 minimum (scales down via `background-size: cover`)
- Content: Abstract/brand-relevant (avoid faces or text that may clash with form)
- Format: JPG (smaller file size) or WebP (better compression)

### 2. Update AuthLayout.razor

```razor
@inherits LayoutComponentBase

<MudThemeProvider />

<MudLayout>
    <MudMainContent Class="auth-background">
        <MudOverlay Visible="true" DarkBackground="true" Absolute="true" Class="auth-overlay">
            <MudContainer MaxWidth="MaxWidth.Small"
                          Class="d-flex flex-column align-center justify-center"
                          Style="min-height: 100vh;">
                @Body
            </MudContainer>
        </MudOverlay>
    </MudMainContent>
</MudLayout>
```

### 3. Add CSS Classes

Add to `wwwroot/app.css`:

```css
/* Auth Layout Background */
.auth-background {
    background-image: url('/images/auth-bg.jpg');
    background-size: cover;
    background-position: center;
    background-repeat: no-repeat;
    background-attachment: fixed;
}

.auth-overlay {
    opacity: 0.65;
}
```

**Opacity rationale**: 0.65 provides sufficient contrast for white text/cards while keeping the image visible. Adjust between 0.5-0.8 based on image brightness.

### 4. Responsive Behavior

- `background-attachment: fixed` prevents scroll jank on mobile
- `background-size: cover` scales image to fill viewport
- `MudContainer` with `MaxWidth.Small` ensures form cards stay narrow on desktop
- On mobile, the image fills naturally behind the centered form

## UX Considerations

| Concern | Solution |
|---------|----------|
| **Performance** | Single image, CSS-only (no JS), `background-size: cover` handles all viewports |
| **Accessibility** | Overlay ensures WCAG AA contrast (4.5:1 minimum) for form text |
| **Dark mode** | `MudOverlay DarkBackground="true"` works with both light/dark themes |
| **Loading** | Image loads in background, form remains functional immediately |
| **Branding** | Image can be swapped per deployment without code changes |

## Files to Modify

1. `src/MSG.BlazorApp.Web/Components/Layout/AuthLayout.razor` — Add overlay wrapper
2. `src/MSG.BlazorApp.Web/wwwroot/app.css` — Add `.auth-background` and `.auth-overlay` classes
3. `src/MSG.BlazorApp.Web/wwwroot/images/auth-bg.jpg` — New default image

## Testing

- [ ] Login page displays with background image
- [ ] Register page displays with background image
- [ ] ForgotPassword page displays with background image
- [ ] ResetPassword page displays with background image
- [ ] Form text is readable against background (contrast check)
- [ ] Responsive: mobile viewports show image without horizontal scroll
- [ ] Dark mode: overlay works with dark theme
