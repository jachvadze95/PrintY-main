# PrintX.Web (Nuxt BFF) image, built and pushed by .github/workflows/images.yml (#109). Build context
# is the repository root: docker build -f src/PrintX/PrintX.Web/Dockerfile .
# Node follows .nvmrc and the engines range in package.json. The tag is pinned with its digest;
# Dependabot (docker) updates both.

FROM node:26.14.0-trixie-slim@sha256:0266f6c9d930c7e62881a56f737231ea23fc02b0e96703da0784a09032f71389 AS build
WORKDIR /repo
# Install from the manifests alone, so that layer is reused while no dependency changes. Install
# scripts are skipped: `nuxt prepare` (postinstall) needs the sources, and `nuxt build` runs it anyway.
COPY package.json package-lock.json .npmrc ./
COPY src/Frontend.Shared/package.json src/Frontend.Shared/
COPY src/PrintX/PrintX.Web/package.json src/PrintX/PrintX.Web/
RUN npm ci --ignore-scripts
# The UI kit imports docs/design/tokens.css.
COPY docs/design/ docs/design/
COPY src/Frontend.Shared/ src/Frontend.Shared/
COPY src/PrintX/PrintX.Web/ src/PrintX/PrintX.Web/
RUN npm run build -w @printverse/printx-web

# Runtime: the self-contained Nitro output only (its server dependencies are bundled), run as the
# image's non-root `node` user. Listens on 3000 (PORT). Runtime config comes from NUXT_* variables.
FROM node:26.14.0-trixie-slim@sha256:0266f6c9d930c7e62881a56f737231ea23fc02b0e96703da0784a09032f71389
ENV NODE_ENV=production
WORKDIR /app
COPY --from=build /repo/src/PrintX/PrintX.Web/.output ./
USER node
EXPOSE 3000
CMD ["node", "server/index.mjs"]
