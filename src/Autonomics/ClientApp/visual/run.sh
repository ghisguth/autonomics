#!/bin/bash
# The visual run (make visual / visual-accept / visual-report); see docs/features/visual-testing.md.
#   run.sh compare   build the SPA on the host, run Playwright in the pinned container, exit 1 on any diff
#   run.sh accept    the same with --update-snapshots=changed, then prune orphaned baselines and list the changes
#   run.sh report    open the HTML report of the last run
# Env: ONLY=<grep> runs only the matching tests (accept then never prunes).
set -euo pipefail

mode=${1:?usage: run.sh compare|accept|report}
client=$(cd "$(dirname "$0")/.." && pwd -P)
repo=$(git -C "$client" worktree list --porcelain | awk 'NR == 1 { print $2 }')
out=/tmp/autonomics/$(basename "$repo")/visual
baselines=$client/visual/baselines

if [[ $mode == report ]]; then
	[[ -f $out/report/index.html ]] || { echo "No report yet: run make visual first." >&2; exit 1; }
	exec open "$out/report/index.html"
fi

docker info >/dev/null 2>&1 || { echo "docker is not running: start Rancher Desktop." >&2; exit 1; }

version=$(node -p "require('$client/package.json').devDependencies['@playwright/test']")
image=mcr.microsoft.com/playwright:v$version-noble
# In a lane worktree node_modules is a symlink to the main checkout: mount the real directory.
modules=$(cd "$client/node_modules" && pwd -P)

# The physical path: Rancher Desktop shares /private/tmp, not the /tmp symlink.
mkdir -p "$out"
out=$(cd "$out" && pwd -P)
rm -rf "$out/results" "$out/report" "$out/produced.txt"
(cd "$client" && VITE_DISABLE_SW=1 npm run build -- --outDir "$out/dist" --emptyOutDir)

args=(npx playwright test -c visual/playwright.config.ts)
mounts=(-v "$client:/app:ro" -v "$modules:/app/node_modules:ro" -v "$out:/out")
if [[ $mode == accept ]]; then
	mkdir -p "$baselines"
	mounts+=(-v "$baselines:/app/visual/baselines")
	args+=(--update-snapshots=changed)
fi
if [[ -n ${ONLY:-} ]]; then
	args+=(--grep "$ONLY")
fi

status=0
docker run --rm --init --ipc=host -w /app -e VISUAL_OUT=/out -e CI=1 "${mounts[@]}" "$image" "${args[@]}" || status=$?

if [[ $mode == compare ]]; then
	if [[ $status -ne 0 ]]; then
		echo "Visual diff: report at $out/report/index.html (make visual-report opens it)." >&2
	fi
	exit "$status"
fi

if [[ $status -ne 0 ]]; then
	echo "Accept failed; baselines changed so far (A added, M modified, D deleted):" >&2
	git -C "$client" status --porcelain --untracked-files=all -- "$baselines" | sed -e 's/^??/A /' -e 's/^ M/M /' -e 's/^ D/D /' >&2
	exit "$status"
fi

if [[ -n ${ONLY:-} ]]; then
	echo "ONLY is set: pruning of orphaned baselines skipped."
elif [[ ! -s $out/produced.txt ]]; then
	echo "No test produced a screenshot: pruning skipped." >&2
else
	while IFS= read -r file; do
		if ! grep -qxF "/app/visual/baselines/${file#"$baselines/"}" "$out/produced.txt"; then
			rm -f "$file"
			echo "orphan deleted: ${file#"$client/"}"
		fi
	done < <(find "$baselines" -name '*.png' | sort)
fi

echo "Baselines changed (A added, M modified, D deleted):"
git -C "$client" status --porcelain --untracked-files=all -- "$baselines" | sed -e 's/^??/A /' -e 's/^ M/M /' -e 's/^ D/D /'
