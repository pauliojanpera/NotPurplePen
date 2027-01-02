**Common rules.** Make sure that your context has the common rules (heading "# Yhteiset säännöt") or an order from a
hook to read them. If it has neither, ask the user with `AskUserQuestion`, before anything else, whether to continue
without them. Name the possible causes: the tracking plugin is off or old, or the clone `../project-coordination` is
missing. If the user does not use the tracking, write `no tracking` to `.git/tracking-decision`. Do not ask if that file
exists or if you are a subagent.

@AGENTS.md
@AGENTS.NotPurplePen.md
@../project-coordination/CLAUDE.md

## Merge messages

A merge into a shared branch (`base`, `basewithfixes`, `dev`, `master` or `feature/svg-target`) says what went in,
since the releases page shows a build's commit message as its entry. Its subject names the work it
brings, as "Merge feature/svg-target, with the SVG export's strings translated, into dev", and never git's default
"Merge branch …". Its body lists the commits the merge brings, one line each, as `git merge --log=100` writes them
(or `git log --no-merges --format='%s (%h)' <target>..<branch>`), and then says how any conflict was resolved.
