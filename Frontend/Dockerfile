#build stage
FROM node:24-slim@sha256:115c0283a4266dd3efe6c0cd3841738842d8fd66fb8b4fd2eebbaee2ff7d27b8 AS build
WORKDIR /app

COPY ./package-lock.json ./
COPY ./package.json ./
RUN npm ci
COPY . ./
ARG VITE_API_URL=/api
ARG APP_VERSION=dev
RUN VITE_APP_VERSION="$APP_VERSION" npm run build

#serve stage
FROM caddy:2@sha256:ba5419d52b77fc3e52d78418342ed27f009d9d36dbae790d12a5dfbbde1b4ab7
COPY Caddyfile /etc/caddy/Caddyfile
COPY --from=build /app/dist /srv
