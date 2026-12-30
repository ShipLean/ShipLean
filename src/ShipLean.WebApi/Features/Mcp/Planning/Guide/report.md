## Report

Hand in the report with `report_task` on your task, once per stop, whether you finished or not. Fill the arguments like this:

- `item`: your task's key.
- `status`: done, blocked or partial.
- `commits`: your commits in order, each with its `repo` (as `git remote get-url origin` prints it), its full `sha` (`git log --format=%H origin/main..HEAD`, only your own commits on a shared branch), its `subject`, its `committed_at` (the author date, `git log -1 --format=%aI <sha>`: ISO 8601 with an offset, never later than a day from now) and, when you have one, its `url`. They go on the task as its changes.
- `answered_comments`: for each open code comment in your brief that you fixed, its `id` and a `reply`. Each reply is posted on the comment's thread and the thread is resolved.
- `pr_url`: the pull request, when there is one.
- `tests_run`: one entry per test command, with its pass and fail counts and how long it took. Summarise the inner loop in one entry. A done report without `tests_run` is refused with nothing written, so send the whole report in one call.
- `acceptance_tests`: the acceptance tests that define done, each with pass or fail.
- `config_files_changed`: every configuration file you changed and why, or leave out.
- `red_tests`: each red test with the task that owns it, or leave out.
- `context_used_k`: the largest your context got, in thousands of tokens. If your tool keeps a transcript with token usage, take the largest input + output of any one model call, with cached input counted once, and set `context_measured` to true. If you can't measure it, send your best guess and leave `context_measured` out.
- `context_start_k`: your context at the first model call, measured the same way. Leave out if you can't measure it.
- `compactions`: how many times your context was compacted, 0 if none. Leave out if you don't know.
- `public_surface`: the types, tools, endpoints and signatures you added that others build on. Signatures only.
- `decisions`: anything a later task would otherwise have to rediscover. Each one the owner should confirm is also recorded with `record_decisions` on your task.
- `gotchas`: what cost you time, and what not to touch.
- `left_undone`: each item with why. Each one becomes an orphan task, so name it so it can be planned.
- `temporary_behaviour`: each file, what its TODO stands in for, and who replaces it.
- `constraint_not_met`: a constraint of the brief you could not meet, and why.

Before you hand in the report, call `log_retrospective` on your task's story with your went_well, went_badly (each with a `root_cause`), improve and not_in_plan points and your raw `failure_log`, and set `partial` when you stop before the work is done. State failures exactly as they occurred; do not soften them. Put the same raw failure log in the report's `gotchas`; the two must say the same thing.

Rules:

- Status done means every acceptance test in your definition of done passes. A task whose own definition of done appears in its left-undone list is not done.
- A check that could not run has not passed. Report partial and name it.
- Status blocked unassigns the task and returns it to the team with your reason, so say precisely what blocks you and what you tried.
- Status partial leaves the task with you; list exactly what is left so a fresh agent can continue.
- Report what happened, not what you hoped. A red test you did not mention is a defect in the report.
- After a review, report again with only the new commits.
