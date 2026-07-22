# Git & GitHub CLI — Quick Reference

Commands actually used (and the errors actually hit) while pushing a local
Unity project folder to a brand-new GitHub repo via Git Bash on Windows.
Kept as a reference for next time, not a tutorial on git in general.

---

## 1. One-time machine setup

Git refuses to create commits until it knows who you are. This is local
metadata (who authored a commit), separate from GitHub login/auth below —
you need both, they don't substitute for each other.

```bash
git config --global user.name "Your Name"
git config --global user.email "you@example.com"
```

If you want your real email hidden from public commit history (GitHub
will otherwise reject pushes that expose it — see §5), use your GitHub
noreply address instead, found at https://github.com/settings/emails:

```bash
git config --global user.email "123456789+yourusername@users.noreply.github.com"
```

## 2. Turn a folder into a local git repo

```bash
cd /f/YourProjectFolder      # Git Bash path for F:\YourProjectFolder
git init
git branch -M main
git add .
git commit -m "Initial commit"
```

Verify the commit actually exists before doing anything else:

```bash
git log --oneline
```

If this errors instead of showing a commit line, the commit above didn't
actually happen — go back and check for an identity error (§1) or a typo
in the commit command.

## 3. Authenticate GitHub CLI (`gh`)

Needed once per machine before `gh repo create`/`gh api` will work.

```bash
gh auth login
```

Choose: **GitHub.com** → **HTTPS** → **Login with a web browser**. It
prints a one-time code and opens your browser — sign in and approve there.

## 4. Create the GitHub repo and push, in one command

```bash
gh repo create <repo-name> --private --source=. --remote=origin --push
```

- `--source=.` — use the current folder's existing git repo as the content
- `--remote=origin` — name the link back to GitHub `origin` (what `git push` expects by default)
- `--push` — push the existing local commit immediately after creating the repo
- Swap `--private` for `--public` if you want it public

This single command replaces the manual sequence of creating the repo on
github.com, copying its URL, and running `git remote add origin <url>`.

## 5. Fixing "push would publish a private email address"

If push fails with `GH007: Your push would publish a private email
address`, your commit's author email doesn't match your GitHub account
and you have "keep my email private" enabled. Fix without exposing your
real email:

```bash
git config --global user.email "123456789+yourusername@users.noreply.github.com"
git commit --amend --reset-author --no-edit
git push -u origin main
```

`--amend --reset-author` only rewrites the commit's author metadata — it
does not touch any file contents.

## 6. Add a collaborator (no dedicated `gh` shortcut — use the raw API)

```bash
gh api --method PUT repos/<owner>/<repo>/collaborators/<their-username> -f permission=admin
```

`permission` values, from least to most access:
| Value | Meaning |
|---|---|
| `pull` | Read-only |
| `triage` | Read + manage issues/PRs, no code changes |
| `push` | **"Write"** — can push/edit code, can't touch repo settings |
| `maintain` | Write + some repo management, no access/security settings |
| `admin` | Full control — same as the owner except delete/transfer |

This sends an invite; the other person must accept it (email or GitHub
notifications) before access takes effect.

---

## Errors actually hit, and the actual cause

| Error | Actual cause |
|---|---|
| `error: unknown switch 'M'` on `git commit -M` | Typo — `-m` (lowercase) is the message flag; `-M` doesn't exist. No commit was created, which cascaded into every push error below. |
| `fatal: No configured push destination` | No remote named `origin` had been added yet. |
| `src refspec main does not match any` | No commit exists on `main` yet — nothing for the branch name to point to. |
| `Please tell me who you are` (or a silently-failed commit with no output) | Missing `git config user.name`/`user.email` (§1) — unrelated to `gh auth login`, which only handles GitHub authentication, not commit authorship. |
| `fatal: 'origin' does not appear to be a git repository` | No remote configured — either `gh repo create` was never run, or it failed earlier and was never retried. |
| `unknown flag: --source.` | Missing `=` — it's `--source=.`, not `--source.`. |
| `To get started with GitHub CLI, please run: gh auth login` from `gh repo create` | Wasn't logged in yet — run `gh auth login` (§3) first. |
| `GH007: Your push would publish a private email address` | See §5. |
