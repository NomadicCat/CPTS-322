FROM nginx:alpine

COPY MysteriumNoir/Build/ /usr/share/nginx/html/Build/
COPY MysteriumNoir/index.html /usr/share/nginx/html/

EXPOSE 80

CMD ["nginx", "-g", "daemon off;"]