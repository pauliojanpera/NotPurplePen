# The palette-stack work

Nov 18, 2026. The palette-stack work changes the architecture of upstream's `Map` and its consumers, as
[Specification.md](Specification.md) describes it. This file tells how the work is organized: its tickets, its branches,
its pull request descriptions and its tracking. The practice is @Pauli's (Nov 18).

| File or folder | Holds |
| --- | --- |
| [Specification.md](Specification.md) | The reference of the architecture. Its preface tells when it binds, and which programs are the oracles. |
| [Glossary.md](Glossary.md) | The names of the concepts of the architecture in the code, in Finnish and in English, and the rules of the names. |
| [GlossaryHandover.md](GlossaryHandover.md) | How a new session continues the glossary work: the rules of the work with @Pauli, what is decided and what is open. |
| [tickets/](tickets/) | The tickets, numbered in order. [000](tickets/000-palette-stack.md) is the epic. The templates: `epic-template.md`, `feature-template.md` and `bug-template.md`. |
| [prs/](prs/) | A pull request description of each branch, with the number of its ticket. The template: `template.md`. |
| [Handover.md](Handover.md) | What a new session reads to continue: the state, the next steps, what waits on @Pauli, the decisions that bind the next steps, and how the work is done. |
| [Record.md](Record.md) | The record: the history of the work and of each branch, the full runs, the measurements, and all the decisions with their dates. |
| [tools/](tools/) | The scripts of the work. Its README tells each script in one sentence, and the loop of a ticket. |
| [oracles/](oracles/) | The oracles of the appearance: each with its source, the values measured from it, and where the work uses it. |
| [figures/](figures/) | The figures of the specification. |

## The architecture comes first

The goal of the work is the structure that the specification separates: pass 1 makes the instances, and pass 2
composites them. feature/multiply-blending is an oracle of the appearance only. The work does not read its code, and
does not take its way, a layer around the drawing of the symbols, as the model of pass 2. The union of a palette
entry can stay implicit in the rendering, but its instances cannot be left out (preface and section 04 of the
specification, @Pauli, Nov 18).

## Sessions

- A session of the work needs no cache of the agents, and it starts no agents (@Pauli, Nov 18). So it does not run
  `agent-cache.py`, although `CLAUDE.md` asks every session to run it.
- A session of the work starts the script that archives the session only when @Pauli lets it archive (Nov 23,
  [Record.md](Record.md), "The archiving of a cloud session").

## Tickets

- The epic gives the goal of the work and its scope, by the chapters of the specification. It names its parts under
  "Erotetut alatehtävät".
- Each part of the work is a ticket: a feature from `feature-template.md`, and a fault from `bug-template.md`.
- A ticket tells the current state, not the events. When a criterion is met, mark it in the ticket.
- Work that is separated from a ticket gets a ticket of its own, which tells where it came from. When the work of a
  ticket fixes a fault of upstream, the fix gets a ticket from `bug-template.md` and a `fix/` branch (@Pauli,
  Nov 18). The first ticket names the separated work under "Erotetut alatehtävät", with its branch, and whether that
  branch is merged into the first ticket's branch.
- A ticket of a part of the architecture has structural acceptance criteria, and not only criteria of the
  appearance ([Record.md](Record.md), "The steps of the work").
- The tickets are written in Finnish.
- A draft ticket sets no requirements for the other work. A session changes a draft only when @Pauli asks (@Pauli,
  Nov 18). A draft is not implemented (@Pauli, Nov 21). @Pauli approves it first as a ticket that is no longer a
  draft, and then it is implemented (@Pauli, Nov 23).

## Branches

- Each ticket has one branch: `feature/<name>` for a feature, and `fix/<name>` for a fault.
- A branch is rooted at `dev`. The work on the palette stack and on `Map_Svg` is the fork's own, and is not offered
  upstream, as both are far from it (@Pauli, Dec 4).
- A branch runs in full on `wip/linux/<name>`, which is `dev` with the branch merged in (`tools/push-wip.sh --base
  dev`). A branch records on itself only the baselines that it moves.
- A fault of upstream's code that the work finds is fixed on a `fix/` branch, rooted where `base` meets upstream (`git
  merge-base origin/base upstream/master`), and merged into the branch that needs it (`../NotPurplePenProgress.md`,
  "Fixes for Purple Pen").
- A branch is done when its ticket's criteria are met and its full run passed.

## Pull request descriptions

- A done branch gets a description in `prs/<number>-<name>.md` from `prs/template.md`, also when no pull request is
  made. No pull request is made yet.
- A description is in English, as upstream reads it, and short and factual. "Changes to be logged" is in Finnish, and
  tells only what a user sees.

## The branch of the epic

- `feature/palette-stack` (0d2148b3) holds pass 1 and pass 2 with the Skia encoding. It is closed: it became the new
  `dev` on Nov 25, and it takes no new parts (@Pauli, Dec 4). `Map_Svg`, the predecessor of the palette-stack work,
  comes into `dev` directly, with ticket 030.
- A merge into `dev` names the work that it brings in its subject, and lists the commits in its body (`CLAUDE.md`,
  "Merge messages"). It tells how a conflict was resolved.

## Tracking

- [Handover.md](Handover.md) tells the present state and the next steps, and nothing that the next steps do not
  need (`AGENTS.NotPurplePen.md`, "The handover of a piece of work").
- [Record.md](Record.md) records each branch: its ticket and description, its full runs, the baselines that it moves,
  and the branches it is merged into. It records the decisions of the work, with @Pauli's dates.
- A document records as @Pauli's decisions only his decisions, and otherwise the facts that were found. A session
  does not give its own reading, its proposal or the practice of another document as a decision or a rule (@Pauli,
  Nov 18).
- `../NotPurplePenProgress.md` tells the state of `dev`, which holds the palette stack since Nov 25. A merge into
  `base`, `basewithfixes`, `dev` or `master` needs @Pauli's word.
