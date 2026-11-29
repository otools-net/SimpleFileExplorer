# Nextcloud (Apache image) over https with the run's certificate (certs/ mounted read only); SQLite, set up at the
# first start by the image's own installer (docker-compose.yml's environment).
FROM nextcloud:31-apache
RUN a2enmod ssl && a2ensite default-ssl \
    && sed -i -e 's#/etc/ssl/certs/ssl-cert-snakeoil.pem#/certs/cert.pem#' \
        -e 's#/etc/ssl/private/ssl-cert-snakeoil.key#/certs/key.pem#' /etc/apache2/sites-available/default-ssl.conf
