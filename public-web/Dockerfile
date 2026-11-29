# Sitio público con Nitro en modo Node (en Cloudflare se usa el preset cloudflare_pages).
# Construir con el contexto raíz: docker build -f public-web/Dockerfile .

FROM node:24-alpine AS build
WORKDIR /workspace

COPY packages/tema/ packages/tema/
COPY public-web/ public-web/

RUN cd public-web && npm ci

# NITRO_PRESET solo afecta al build. No pasar NUXT_DATABASE_URL ni secretos aquí:
# los valores de runtimeConfig presentes en el build acaban en el bundle.
RUN cd public-web && NITRO_PRESET=node-server npm run build

FROM node:24-alpine AS runtime
WORKDIR /app

ENV NITRO_PORT=3000 \
    NITRO_HOST=0.0.0.0 \
    NODE_ENV=production

COPY --from=build /workspace/public-web/.output/ ./

EXPOSE 3000
HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=3 \
    CMD wget -q -O - http://127.0.0.1:3000/api/health >/dev/null || exit 1

CMD ["node", "server/index.mjs"]
