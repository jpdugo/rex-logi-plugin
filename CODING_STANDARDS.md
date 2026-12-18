# Coding standards

Rules the code in this repository follows. Read this before writing or
reviewing code, and update it when a change establishes or retires a rule.

## Concurrency

- State that both the background poll loop and a key press can reach is
  accessed under synchronization. The plugin runs presses and polls on
  different threads, so an unguarded collection or counter shared between them
  can be mutated concurrently.
- Nothing awaited while the press queue is held waits without a time limit. A
  stalled external process or request there would block every later key
  press, so each such wait is bounded.

## Files other programs write

- A file the plugin reads but does not own is read within fixed limits: bytes
  taken from one open handle, never from a pipe or a link, and work in the
  parser capped. A size checked with a stat before the read, or a count
  multiplied without a check, does not bound anything.

## Failure isolation

- A failure in one tile stays in that tile. When a tile cannot be updated or
  pressed, the error is logged, the tile keeps its last state, and the poll
  loop and the other tiles carry on.

## Tests

- Tests do not start real processes or raise real applications. Code that
  would bring Rex forward or launch anything receives a no-op stand-in, so a
  test run does not depend on, or disturb, the developer's machine.

## Tile faces

- Status rings mean agent status and nothing else. A tile whose key performs a
  different kind of action draws its own distinct face, so it cannot be read
  as an agent state.

## Maintaining this file

A defect class enters this file only when it appeared in a review finding the
author fixed, a fix commit, a cleanup that removed it across the codebase, or
a solution record, and no check covers it. State the class as a condition in a
few sentences that stay true without naming volatile numbers or symbols, and
group rules by area.
