FROM node:20 AS build
WORKDIR /src/WebAppBuilder.Designer.Web
COPY WebAppBuilder.Designer.Web/package.json WebAppBuilder.Designer.Web/package-lock.json ./
RUN npm ci
COPY WebAppBuilder.Designer.Core/SourceCode/Rules/*.json /src/WebAppBuilder.Designer.Core/SourceCode/Rules/
COPY WebAppBuilder.Designer.Web/ ./
RUN npm run build

FROM nginx:1.27-alpine
COPY WebAppBuilder.Designer.Web/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/WebAppBuilder.Designer.Web/dist/web-app-builder.designer.web/browser /usr/share/nginx/html
