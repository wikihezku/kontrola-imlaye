web: gunicorn --bind 0.0.0.0:${PORT:-8000} --workers 4 --timeout 60 'imla:create_app()'
scan: flask --app imla scan
