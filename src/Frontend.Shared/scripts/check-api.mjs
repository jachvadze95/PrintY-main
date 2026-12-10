// Fails when a generated API client differs from what is committed: modified, deleted or new
// files under src/api/<api>/generated. Run through `npm run check:api`, after `generate:api`.
// Hand-written files next to the generated folders (create-printx-api.ts, tests) are not
// checked, so local edits there never read as a stale client.
import { execFileSync } from 'node:child_process'

const generated = ':(glob)src/api/*/generated/**'

const changes = execFileSync(
    'git',
    ['status', '--porcelain', '--untracked-files=all', '--', generated],
    {
        encoding: 'utf8',
    },
)

if (changes.trim()) {
    console.error(
        'The generated API client is stale. Run `npm run generate:api -w @printverse/frontend-shared` and commit the result:',
    )
    console.error(changes)
    execFileSync('git', ['--no-pager', 'diff', '--stat', '--', generated], { stdio: 'inherit' })
    process.exit(1)
}
console.log('The generated API client matches the committed OpenAPI document.')
