---
date: 2026-12-14
title: 서울 EC2 게임 서버 배포
tags: [infra, server, client]
---

# 서울 EC2 게임 서버 배포

## 목적 / 배경

- 게임 빌드가 서울 EC2의 고정 주소를 사용하도록 원격 서버를 배포했다.

## 변경 내용

- AWS `management` 프로필의 `wsgame-seoul`에서 게임과 경매장을 Docker Compose로 기동했다. 배포 소스는 클라이언트 체크아웃과 동일한 `b27cf164d3d4`이며, EC2에서는 `/home/ec2-user/wsgame/releases/b27cf164d3d4/Server`에 있다.
- `Assets/StreamingAssets/ServerSettings.json`의 원격 서버 주소를 Elastic IP로 바꿨다.

## 주요 결정 / 근거

- 공개 서버는 빌드의 Steam 로그인에 맞췄다. EC2의 `/home/ec2-user/wsgame/runtime.env`는 접근 권한 600으로 두고, 배포용 Compose 오버라이드 `/home/ec2-user/wsgame/compose.production.yml`에서 개발용 ID 로그인을 끈다.
- 게임 TCP `30329`만 공개한다. 호스트에서 접근하는 경매장 포트 `30330`은 루프백에 묶는다.
- 게임과 경매장에 새 영구 볼륨을 사용했다. 기존 PC의 계정과 경매 데이터는 이관하지 않았다.

## 확인 / 후속

- 두 컨테이너 기동, 게임 SQLite `quick_check`, 클라이언트 네트워크에서 게임 Ping/Pong을 확인했다. 실제 Steam 계정 로그인은 추가 확인이 필요하다.
- 이미 배포한 실행 파일은 해당 빌드 폴더의 `StreamingAssets/ServerSettings.json`을 바꿔야 새 서버를 사용한다.
