#!/usr/bin/env bash
# Runs the tests of what changed, the most important ones, or all of them (docs/design/testing.md).
#
#   tests/run.sh             the tests of what you changed since main, also what isn't committed
#   tests/run.sh branch      the same and the smoke tests, as GitHub does for a branch
#   tests/run.sh smoke       only the smoke tests
#   tests/run.sh full        all of them, before anything goes into main
#   tests/run.sh --list      shows which tests it would run, also after branch or smoke
set -euo pipefail
cd "$(dirname "$0")/.."

# They look at every page of the app, so they are also affected by a change in any feature.
every_page=(IntegrationTests.App. IntegrationTests.Permissions.HiddenContentTests. WikiNatin.Tests.)
smoke=("${every_page[@]}" IntegrationTests.Permissions.AccessTests. IntegrationTests.Accounts.SignInTests. IntegrationTests.Pages.PagesTests.)
features=src/WikiNatin.Web/Features
tests=tests/WikiNatin.IntegrationTests

mode=affected
list=false
for argument in "$@"; do
    case "$argument" in
        affected | branch | smoke | full) mode=$argument ;;
        --list) list=true ;;
        *) sed -n '2,8s/^# \{0,1\}//p' "$0" >&2; exit 2 ;;
    esac
done

declare -A picked=()
pick() { local name; for name in "$@"; do picked[$name]=1; done; }

# The test classes in these files, as WikiNatin.IntegrationTests.Pages.DraftTests.
pick_files() {
    local file name
    for file in "$@"; do
        name=${file#tests/}
        name=${name%.cs}
        pick "${name//\//.}."
    done
}

# The test classes with one of these texts in them.
pick_naming() {
    local files
    mapfile -t files < <(printf '%s\n' "$@" | grep -rlF -f - "$tests" --include='*Tests.cs' --exclude-dir=obj --exclude-dir=bin || true)
    pick_files "${files[@]}"
}

# The tables that the code in a folder uses, by db.PageTags or in SQL.
list_tables() {
    local all
    all=$(grep -oE 'DbSet<[A-Za-z]+> [A-Za-z]+' src/WikiNatin.Data/WikiDbContext.cs | cut -d' ' -f2 | to_table | cat - <(printf 'roles\nuser_roles\n'))
    { grep -rhoE '\bdb\.[A-Z][A-Za-z]+' "$1" --include='*.cs' | cut -d. -f2 | to_table
      grep -rhoE '\b(FROM|JOIN|INTO|UPDATE) [a-z_]+' "$1" --include='*.cs' | cut -d' ' -f2; } | sort -u | grep -xF "$all" || true
}

to_table() { sed -E 's/([a-z])([A-Z])/\1_\2/g' | tr '[:upper:]' '[:lower:]'; }

# The tests of a feature, of the features that use it, and every other test that names it or opens one of its pages.
pick_feature() {
    local name=$1 user file texts tables names
    local users=("$name")
    while IFS= read -r file; do
        user=${file#"$features"/}
        [[ $user == */* ]] && users+=("${user%%/*}")
    done < <(grep -rlE "Features\.$name\b|[\"/]$name/[A-Za-z_]" "$features" --include='*.cs' --include='*.cshtml' || true)

    # And of those that use the same tables. Not the ones almost every feature uses.
    names=$(list_tables "$features/$name" | grep -vxE 'nodes|spaces|users|page_revisions' | paste -sd'|' || true)
    if [[ -n $names ]]; then
        # In C#, page_tags is PageTags.
        tables=$(sed -E 's/(^|_|\|)([a-z])/\1\u\2/g; s/_//g' <<< "$names")
        while IFS= read -r file; do
            user=${file#"$features"/}
            users+=("${user%%/*}")
        done < <(grep -rlE "\bdb\.($tables)\b|\b(FROM|JOIN|INTO|UPDATE) ($names)\b" "$features" --include='*.cs' || true)
    fi

    for user in "${users[@]}"; do
        if [[ -d $tests/$user ]]; then pick "IntegrationTests.$user."; fi
    done

    # Of @page "/comments/new/{pageId:long}", the part before the number.
    mapfile -t texts < <(grep -rhoE '@page "/[^"{]+' "$features/$name" --include='*.cshtml' | cut -d'"' -f2)
    pick_naming "Features.$name;" "${texts[@]}"
}

pick_changed() {
    local base file name
    if ! base=$(git merge-base origin/main HEAD 2>/dev/null); then
        mode=full
        echo "There is no origin/main to compare with."
        return
    fi
    while IFS= read -r file; do
        case "$file" in
            tests/*Tests.cs)
                if [[ -f $file ]]; then pick_files "$file"; fi ;;
            tests/run.sh | tests/install-*) ;;
            "$features"/Shared/* | tests/* | *.csproj | *.props | *.targets | *.config | *.json | *.sln*)
                mode=full ;;
            "$features"/*/*)
                name=${file#"$features"/}
                pick "${every_page[@]}"
                pick_feature "${name%%/*}" ;;
            src/WikiNatin.Web/wwwroot/*)
                pick "${every_page[@]}"
                pick_naming "$(basename "$file")" ;;
            # The tables, what every page uses, and anything this script doesn't know.
            src/*)
                mode=full ;;
            *) ;; # Such as docs. The install tests are for Docker, linux/, windows/ and the scripts.
        esac
        if [[ $mode == full ]]; then
            echo "Everything can be affected by $file."
            return
        fi
    done < <(git -c core.quotePath=false diff --name-only --no-renames "$base"; git -c core.quotePath=false ls-files --others --exclude-standard)
}

case "$mode" in
    affected) pick_changed ;;
    branch) pick "${smoke[@]}"; pick_changed ;;
    smoke) pick "${smoke[@]}" ;;
esac

# Only the newest are read (Setup/RunOrder.cs).
if [[ -d tests/TestResults ]]; then
    find tests/TestResults -name '*.trx' -printf '%T@ %p\n' | sort -rn | tail -n +41 | cut -d' ' -f2- | tr '\n' '\0' | xargs -0r rm -f
fi

if [[ $mode == full ]]; then
    echo "Running all tests."
    $list || dotnet test
elif [[ ${#picked[@]} -eq 0 ]]; then
    echo "No tests are affected."
else
    # Without a class whose whole folder is already in.
    names=()
    while IFS= read -r name; do
        folder=${name#WikiNatin.}
        folder=${folder%.*.}.
        [[ $folder != "$name" && -n ${picked[$folder]:-} ]] || names+=("$name")
    done < <(printf '%s\n' "${!picked[@]}" | sort)
    printf 'Running %s\n' "${names[@]}"
    filter=$(printf '|FullyQualifiedName~%s' "${names[@]}")
    $list || dotnet test --filter "${filter:1}"
fi
