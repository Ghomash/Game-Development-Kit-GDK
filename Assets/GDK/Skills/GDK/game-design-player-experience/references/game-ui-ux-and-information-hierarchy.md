# Game UI/UX & Information Hierarchy

## Purpose
Help the AI design the player's information environment: what is visible, what matters now, how the player moves between screens, and whether the interface supports the intended input devices.

## Information hierarchy
For every gameplay moment, identify:
- primary information: what the player must notice now;
- secondary information: useful context that should not compete;
- persistent information: health, resources, objectives, status, or navigation;
- contextual information: prompts or details shown only when relevant;
- deferred information: details that can wait until a menu, pause, or result screen.

Avoid presenting every available statistic at once. The HUD should support decisions, not simply display all system data.

## HUD and screen composition
Consider readability at the actual gameplay scale, distance from the screen, expected viewing time, safe areas, aspect ratios, resolution changes, text scaling, localization expansion, and device orientation. Keep critical information away from cutout/notch and overscan regions where applicable.

## Screen flow
Treat menus and overlays as a coherent navigation structure:
- where the player enters;
- what action opens the next screen;
- how Back/Cancel behaves;
- which screen receives input;
- how the player returns to the previous context;
- what happens when a modal or confirmation is open.

Avoid dead ends, unexpected context loss, and inconsistent Back behavior.

## Input and focus
Design for the actual supported input methods: keyboard, mouse, controller, touch, or accessibility devices. Focus, selected, hover, pressed, disabled, loading, success, and error states should be distinguishable. Controller users must not be stranded in a screen designed only for pointer input.

## Event-driven information
The interface should reflect meaningful game-state changes. A player should not need to infer success from a button animation alone. Distinguish input acknowledgement, pending action, authoritative success, and failure. Avoid stale or duplicated information.

## Accessibility
Consider contrast, text size, color-independent status, captions, icon labels, focus visibility, input remapping, screen-reader semantics where supported, reduced motion, and clear error language.

## UI feedback versus Game Juice
Button animation and HUD motion can reinforce feedback, but should not obscure the information being communicated. Decorative motion must not delay critical state updates or block navigation.

## Review questions
- What is the most important thing on screen right now?
- Can the player understand the current state without sound or color alone?
- Can every screen be navigated with the supported inputs?
- Does the UI adapt to the target devices and safe areas?
- Does the displayed state match the actual game state?
