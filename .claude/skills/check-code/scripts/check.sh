#!/bin/sh
# Lists what the check-code skill must look at in the changed code files, and verifies them at the end. SKILL.md
# explains `list` and `verify`.
set -f
IFS='
'
cd "$(git rev-parse --show-toplevel)" || exit 1

code_files() {
    grep -E '^(packages|tests)/.*\.(cs|csproj)$' | grep -vE '/(bin|obj)/' | sort -u
}

names() { git -c core.quotePath=false "$@" --name-only --diff-filter=ACMR; }

changed_files() {
    {
        names diff HEAD
        names diff --cached
        git -c core.quotePath=false ls-files --others --exclude-standard

        if [ "$branch" ]; then names diff "$(git merge-base origin/main HEAD)" HEAD; fi
    } | code_files | while read -r file; do [ -f "$file" ] && echo "$file"; done
}

# The C# files in packages/, the only ones that need XML documentation.
documented_files() { echo "$files" | grep -E '^packages/.*\.cs$'; }

# The types and members without XML documentation, or whose block lacks <author> or <since>. A block with
# <inheritdoc /> needs neither tag. It does not see interface and enum members, which have no modifier.
undocumented() {
    awk '
        FNR == 1 { block = "" }
        /^[ \t]*\/\/\// { block = block $0 "\n"; next }
        /^[ \t]*(\/\/|\[)/ { next }
        /^(    )?(public|internal|private|protected) / {
            if (block == "") print FILENAME ":" FNR ": " $0
            else if (block !~ /<inheritdoc/ && (block !~ /<author>/ || block !~ /<since>/))
                print FILENAME ":" FNR ": (no <author> or <since>) " $0
        }
        { block = "" }' "$@"
}

# The XML documentation lines longer than 140 columns. Code lines may be longer.
wide() { awk '/^[ \t]*\/\/\// && length($0) > 140 { print FILENAME ":" FNR }' "$@"; }

# A class, struct or record that no test names.
untested() {
    case "$1" in packages/*.cs) ;; *) return ;; esac

    grep -qE '^(public|internal) .*(class|struct|record) ' "$1" || return

    name=$(basename "$1" .cs)

    [ -d tests ] &&
        grep -rqE "(^|[^A-Za-z0-9_])$name(Tests)?([^A-Za-z0-9_]|$)" tests --include='*.cs' --exclude-dir=bin --exclude-dir=obj ||
        echo "$1"
}

command=$1
branch=
accepted=

[ $# -gt 0 ] && shift

case "$command" in
    list | verify) ;;
    *) echo 'Use list or verify.' >&2; exit 1 ;;
esac

while [ $# -gt 0 ]; do
    case "$1" in
        --branch) branch=1 ;;
        --untested) accepted="$accepted$IFS$2"; shift ;;
        *) echo "Unknown option $1" >&2; exit 1 ;;
    esac
    shift
done

files=$(changed_files)

[ "$files" ] || { echo 'No code file changed.'; exit 0; }

sources=$(documented_files)
missing=$([ "$sources" ] && undocumented $sources)
long=$([ "$sources" ] && wide $sources)
lacking=$(for file in $files; do untested "$file"; done)

if [ "$command" = list ]; then
    echo 'Code files to check:'
    echo "$files" | sed 's/^/  /'
    [ "$missing" ] && printf '\nWithout XML documentation, <author> or <since>:\n%s\n' "$missing"
    [ "$long" ] && printf '\nXML documentation lines over 140 columns:\n%s\n' "$long"
    [ "$lacking" ] && printf '\nNo test names this type:\n%s\n' "$lacking"
    exit 0
fi

failed=

[ "$missing" ] && { printf 'Without XML documentation, <author> or <since>:\n%s\n' "$missing" >&2; failed=1; }
[ "$long" ] && { printf 'XML documentation lines over 140 columns:\n%s\n' "$long" >&2; failed=1; }

for file in $lacking; do
    echo "$accepted" | grep -qxF "$file" ||
        { echo "No test names the type of $file. Write a test, or give --untested $file." >&2; failed=1; }
done

[ "$failed" ] && exit 1

echo "Verified $(echo "$files" | wc -l | tr -d ' ') files."
