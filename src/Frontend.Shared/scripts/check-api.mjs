// Fails when the generated API client differs from what is committed: modified, deleted or
// new files under src/api. Run through `npm run check:api`, after `generate:api`.
import { execFileSync } from 'node:child_process'

const changes = execFileSync('git', ['status', '--porcelain', '--', 'src/api'], {
    encoding: 'utf8',
})

if (changes.trim()) {
    console.error(
        'The generated API client is stale. Run `npm run generate:api -w @printverse/frontend-shared` and commit the result:',
    )
    console.error(changes)
    execFileSync('git', ['--no-pager', 'diff', '--stat', '--', 'src/api'], { stdio: 'inherit' })
    process.exit(1)
}
console.log('The generated API client matches the committed OpenAPI document.')
