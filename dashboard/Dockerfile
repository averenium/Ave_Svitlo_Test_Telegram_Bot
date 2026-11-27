# Збірка: podman build -t evgenles/ave-svitlo-dashboard:0.1 dashboard
FROM docker.io/node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
RUN npm run build

# nginx без root, слухає 8080
FROM docker.io/nginxinc/nginx-unprivileged:1.29-alpine
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
# Сервіс бота (повне ім'я: directive resolver не використовує search-домени); перевизначається змінною середовища
ENV BOT_UPSTREAM=http://ave-svitlo-test-bot-service.ave-svitlo.svc.cluster.local:9191     NGINX_ENTRYPOINT_LOCAL_RESOLVERS=1
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 8080
