FROM node:26 AS build

WORKDIR /build

RUN npm install -g pnpm@12
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
RUN pnpm install --frozen-lockfile

COPY . ./
RUN pnpm run build

FROM node:26-slim AS final

WORKDIR /app

ENV NODE_ENV=production
ENV NUXT_HOST=0.0.0.0
ENV PORT=8080
EXPOSE 8080

COPY --from=build /build/.output ./.output

USER node
ENTRYPOINT ["node", ".output/server/index.mjs"]
