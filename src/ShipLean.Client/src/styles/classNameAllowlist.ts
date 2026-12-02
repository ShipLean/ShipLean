// Class names the classNames guard (classNames.test.ts) lets through although neither Tailwind nor any stylesheet under
// src defines them, counted per file under src/ShipLean.Client/src/. A file must have exactly its count: removing a use
// means lowering the count, and deleting the line once it reaches zero. Only for a class that is a hook for script or
// a test, never for a style that is meant to apply.
export const classNameAllowlist: { file: string; className: string; count: number; why: string }[] =
  [];
