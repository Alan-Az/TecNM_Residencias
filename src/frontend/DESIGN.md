# Institutional frontend design

Use the shared components and semantic tokens for the TecNM Residencias interface. Keep visible text in Mexican Spanish.

## Page layout

- Use `UiBasePage` for route content. Its default is fluid. For a compact page such as sign-in or a missing route, pass `:fluid="false"`.
- Configure the header and sidebar independently in `src/app/layouts/mainLayout.config.ts`. Their visibility and each brand’s title and logo are independent.
- Use `UiTable` for scrollable data. Use its default slot when custom headers, sorting or cell controls need existing table markup.
- Use `UiDialog` or the institutional `TecnmModal` adapter for new dialogs. Preserve keyboard dismissal when the dialog can close and restore focus on dismissal.

## Color and interaction

- Use the semantic color variables defined for both themes in `src/shared/styles/global.css`. Existing `--tecnm-*` names are aliases. For institutional text on normal surfaces, use `--color-primary-text`.
- Wrap asynchronous changes with `useMutation` and bind the pending state to the controls that submit them. Confirmation is part of the user action.
- Check both themes at 375 px and desktop widths. Verify focus, table scrolling and the header and sidebar combinations.

See the [TecNM UI design specification](../docs/specs/08-ui-design-system.md) for the institutional palette and component conventions.
