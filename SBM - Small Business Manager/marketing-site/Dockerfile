FROM nginx:1.28-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY index.html site.css site-overrides.css site.js /usr/share/nginx/html/
COPY assets /usr/share/nginx/html/assets
COPY config.js.template /etc/nginx/templates/config.js.template
EXPOSE 80
