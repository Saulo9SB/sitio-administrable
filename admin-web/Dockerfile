# Admin estático servido por nginx, con proxy /api a la AdminApi.
# Construir con el contexto raíz: docker build -f admin-web/Dockerfile .

FROM node:24-alpine AS build
WORKDIR /workspace

# @sitio/tema es una dependencia file:../packages/tema, así que debe copiarse antes del npm ci.
COPY packages/tema/ packages/tema/
COPY admin-web/ admin-web/

# VITE_* se hornea en el bundle: si cambia IMAGES_ORIGIN hay que reconstruir esta imagen.
ARG VITE_IMAGENES_ORIGEN=""
ARG VITE_NOMBRE_COMERCIAL="Tienda"
ENV VITE_IMAGENES_ORIGEN=$VITE_IMAGENES_ORIGEN \
    VITE_NOMBRE_COMERCIAL=$VITE_NOMBRE_COMERCIAL

RUN cd admin-web && npm ci && npm run build-only

FROM nginx:1.27-alpine AS runtime
COPY admin-web/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /workspace/admin-web/dist/ /usr/share/nginx/html/

EXPOSE 80
HEALTHCHECK --interval=10s --timeout=3s --start-period=10s --retries=3 \
    CMD wget -q -O - http://127.0.0.1/ >/dev/null || exit 1
