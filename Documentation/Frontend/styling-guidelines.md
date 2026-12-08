# AI Design Instructions – Frontend Styling

When designing, implementing or modifying frontend components, follow these guidelines and inspect the actual `app.css` first.

## Design Principles

- Treat `app.css` as the application's shared design system.
- Prefer combining existing general-purpose classes.
- Do not create classes just because an element belongs to a particular component or page.
- Links should use the shared link styling; buttons should use the shared button styling, regardless of where they appear.
- Component-specific classes should primarily describe unique structure or behaviour, not repeat global visual styling.
- Keep HTML and CSS simple, consistent and maintainable.

## Design Tokens

- Use the variables defined in `:root` for colours, typography, spacing, borders, radii, layout and transitions.
- Do not hardcode a value when an appropriate token exists.
- Do not change global tokens to solve a local component issue.

## Reusable Classes

Check `app.css` before adding CSS. The shared classes include:

- **Layout:** `page-container`, `section`, `section-header`, `hero-page` (full-height page whose background goes up under the NavBar)
- **Flex:** `flex`, `flex-column`, `flex-center`, `flex-between`, `flex-wrap`, `flex-1`
- **Alignment:** `align-center`, `align-start`, `align-end`, `align-stretch`, `justify-center`, `justify-end`
- **Spacing:** `gap-xs`, `gap-sm`, `gap-md`, `gap-lg`, `gap-xl`
- **Grid:** `grid`, `grid-2`, `grid-3`, `grid-4`
- **Sizing:** `w-full`, `max-width`
- **Typography:** `text-muted`, `text-primary`, `text-accent`, `text-small`, `text-xs`, `text-center`, `text-left`, `text-right`
- **Links:** `link`, `link-muted`, `link-primary`, `link.active`, `link.disabled`
- **Buttons:** `btn`, `btn-primary`, `btn-secondary`, `btn-outline`, `btn-ghost`
- **Surfaces:** `surface`, `surface-hover`, `card`, `card-body`, `card-header`, `card-footer`
- **Forms:** `form-group`, `form-label`, `form-control`, `form-check`, `form-check-input`
- **Badges:** `badge`, `badge-primary`, `badge-accent`, `badge-neutral`, `badge-success`
- **Borders:** `divider`, `border`, `border-top`, `border-bottom`
- **Other:** `rounded`, `rounded-full`, `shadow`, `sticky`, `relative`, `hide-mobile`, `show-mobile`

The list is a guide, not a substitute for checking the current stylesheet and the actual behaviour of each class.

## Adding CSS

1. First try to compose the required result from existing classes and semantic HTML.
2. If a missing behaviour or layout utility would be useful across multiple components, add one generic class to `app.css`.
3. Add a component-specific class only for genuinely unique structure, layout or interaction.
4. Avoid aliases, duplicate utilities and classes that differ only by component name.
5. Do not add a generic class speculatively; add it when there is a real use case.

## Responsiveness and Accessibility

- Support desktop, tablet and mobile layouts.
- Reuse the shared breakpoints and responsive utilities.
- Use flexible sizing where appropriate.
- Preserve semantic HTML and keyboard interaction.
- Provide visible focus states and distinguish disabled states.
- Do not rely on colour alone to communicate state.

## Restrictions

- Do not use inline styles.
- Do not duplicate rules already present in `app.css`.
- Do not introduce a new CSS framework or library without need.
- Do not create a component stylesheet without a clear reason.
- Do not remove or overwrite existing styles without checking what they are used for.
- Be aware of existing framework styles (for example Bootstrap) and avoid accidental class-name conflicts.

## Implementation Summary

When implementing a component, briefly state:

- Which shared classes are reused.
- Whether any new CSS was added and why it is reusable or genuinely component-specific.

## Goal

Most UI should be built by combining a relatively small set of shared design tokens and general-purpose classes. Components should not need their own versions of common links, buttons, spacing, typography or layout styles.