# VideoStreaming — просмотр RTSP-камер в браузере

Все три проекта зависят только от `Common/Zs.Common`. Тестов нет.

## Проекты

- **Zs.RtspToHlsConverter** — Worker, запускающий внешний **ffmpeg** (RTSP → HLS-сегменты с ротацией через delete_segments). Пути/URI из конфигурации; ffmpeg ставится в образ, не монтируется с хоста.
- **Zs.VideoPlayer.WebApi** — API «фото и видео из RTSP-потока» (библиотека Nager.VideoStream), Swagger. Порт **6001**.
- **Zs.VideoPlayer.ClientApp** — веб-клиент просмотра. Порт **6002**.

## Деплой

`docker-compose.video-streaming.yml`: rtsp-to-hls-converter (без портов, том `/opt/videos`), web-api (6001), client-app (6002). Образы linux/arm64, конфиги из `/opt/configs:ro`.
