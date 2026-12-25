#!/usr/bin/env bash
# tools/ev suggest 가 만든 수정안 (견습 기사 기준, 규칙 커밋 642fd4c). 아직 적용되지 않았다. 컨펌 뒤 프로젝트 루트에서 실행.
# 전제(가정): 모든 캐릭터 체력=50  ← 이 값들은 아래 명령에 들어 있지 않다
set -eu
# 1막 일반 몹 공격 배수 (일반층 평균 0.7 → 6.1, 목표 6): 0.55 → 1.2
# 2막 일반 몹 공격 배수 (일반층 평균 1.7 → 5.5, 목표 6): 1 → 1.45
# 3막 일반 몹 공격 배수 (일반층 평균 4.0 → 6.3, 목표 6): 1 → 1.3
# 5막 일반 몹 공격 배수 (일반층 평균 11.2 → 5.8, 목표 6): 1.2 → 1
# 1층 몹 예산 (0.1 → 0.9, 목표 6) · **다이얼 범위 끝, 목표에 못 닿음**: 13 → 23
# 2층 몹 예산 (2.3 → 5.7, 목표 6): 19 → 34
# 4층 몹 예산 (3.3 → 6.7, 목표 6): 32 → 49
# 5층 몹 예산 (18.9 → 8.4, 목표 6) · **다이얼 범위 끝, 목표에 못 닿음**: 40 → 24
# 7층 몹 예산 (14.7 → 5.9, 목표 6): 30 → 20
# 8층 몹 예산 (3.8 → 6.4, 목표 6): 30 → 37
# 10층 몹 예산 (2.6 → 4.9, 목표 6): 36 → 64
# 11층 몹 예산 (0.8 → 2.9, 목표 6) · **다이얼 범위 끝, 목표에 못 닿음**: 34 → 61
# 13층 몹 예산 (3.3 → 4.6, 목표 6): 24 → 36
# 16층 몹 예산 (3.6 → 7.4, 목표 6): 38 → 55
# 17층 몹 예산 (12.9 → 7.6, 목표 6) · **다이얼 범위 끝, 목표에 못 닿음**: 42 → 26
# 22층 몹 예산 (2.9 → 6.6, 목표 6): 51 → 64
# 3층 엘리트 오크 족장 공격력 (32.6 → 18.6, 목표 10) · **다이얼 범위 끝, 목표에 못 닿음**: 10 → 3
# 6층 보스 리치 왕 공격력 (28.5 → 14.8, 목표 14): 10 → 7
# 9층 엘리트 철갑 대장 공격력 (16.8 → 9.4, 목표 10): 9 → 5
# 12층 보스 검은 서의 대마법사 공격력 (4.9 → 12.4, 목표 14): 11 → 14
# 15층 엘리트 룬 기사단장 공격력 (17.1 → 10.9, 목표 10): 10 → 3
# 18층 보스 눈먼 왕 공격력 (9.0 → 13.3, 목표 14): 12 → 24
# 21층 엘리트 태엽 집행관 공격력 (13.0 → 8.9, 목표 10): 14 → 12
# 27층 엘리트 거울 군주 공격력 (13.7 → 9.6, 목표 10): 12 → 6
python tools/bal.py set curve.ActAtkX[0] 1.2
python tools/bal.py set curve.AtkFixMul[1] 1.45
python tools/bal.py set curve.AtkFixMul[2] 1.3
python tools/bal.py set curve.AtkFixMul[4] 1
python tools/bal.py set stage.1.budget 23
python tools/bal.py set stage.2.budget 34
python tools/bal.py set stage.4.budget 49
python tools/bal.py set stage.5.budget 24
python tools/bal.py set stage.7.budget 20
python tools/bal.py set stage.8.budget 37
python tools/bal.py set stage.10.budget 64
python tools/bal.py set stage.11.budget 61
python tools/bal.py set stage.13.budget 36
python tools/bal.py set stage.16.budget 55
python tools/bal.py set stage.17.budget 26
python tools/bal.py set stage.22.budget 64
python tools/bal.py set orc_chief.atk 3
python tools/bal.py set lich.atk 7
python tools/bal.py set iron_captain.atk 5
python tools/bal.py set archmage.atk 14
python tools/bal.py set rune_lord.atkL 3
python tools/bal.py set blindking.atkL 24
python tools/bal.py set winder.atkL 12
python tools/bal.py set mirrorlord.atkL 6
