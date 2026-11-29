# Apache httpd with mod_dav over https, Basic sign-in (ann / "pass word:1"): the WebDAV server of a NAS or web host.
FROM httpd:2.4.62
COPY webdav.conf /usr/local/apache2/conf/extra/webdav.conf
RUN echo "Include conf/extra/webdav.conf" >> conf/httpd.conf \
    && mkdir -p var && chown www-data:www-data var \
    && htpasswd -cb conf/dav.passwd ann 'pass word:1'
