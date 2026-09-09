# Build context: repository root.
#   docker build -f src/EducationAssistant.FE/Dockerfile -t educationassistant-web .
FROM node:20-alpine AS build
WORKDIR /client
COPY src/EducationAssistant.FE/client/package.json src/EducationAssistant.FE/client/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY src/EducationAssistant.FE/client/ ./
# angular.json outputPath is ../wwwroot → /wwwroot/browser
RUN npm run build:prod

FROM nginx:1.27-alpine AS runtime
COPY deploy/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /wwwroot/browser /usr/share/nginx/html
EXPOSE 80
HEALTHCHECK --interval=30s --timeout=3s CMD wget -qO- http://localhost/ >/dev/null || exit 1
