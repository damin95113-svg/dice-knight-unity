#!/usr/bin/env bash
# tools/ev suggest 가 만든 수정안 (견습 기사 기준, 규칙 커밋 256ba8a). 아직 적용되지 않았다. 컨펌 뒤 프로젝트 루트에서 실행.
# 전제(가정): 모든 캐릭터 체력=50  ← 이 값들은 아래 명령에 들어 있지 않다
set -eu
# 1막 일반 몹 공격 배수 (일반층 평균 0.7 → 9.8, 목표 10): 0.55 → 1.55
# 2막 일반 몹 공격 배수 (일반층 평균 1.7 → 8.2, 목표 10): 1 → 1.75
# 3막 일반 몹 공격 배수 (일반층 평균 4.0 → 11.1, 목표 10): 1 → 1.65
# 4막 일반 몹 공격 배수 (일반층 평균 5.7 → 8.5, 목표 10): 1.1 → 1.25
# 1층 몹 예산 (0.4 → 1.3, 목표 10): 13 → 22
# 2층 몹 예산 (5.1 → 8.9, 목표 10): 19 → 30
# 4층 몹 예산 (5.2 → 10.3, 목표 10): 32 → 43
# 5층 몹 예산 (28.3 → 15.1, 목표 10) · **다이얼 범위 끝, 목표에 못 닿음**: 40 → 24
# 7층 몹 예산 (19.4 → 10.5, 목표 10): 30 → 19
# 10층 몹 예산 (3.6 → 9.7, 목표 10): 36 → 64
# 11층 몹 예산 (1.9 → 5.1, 목표 10) · **다이얼 범위 끝, 목표에 못 닿음**: 34 → 61
# 13층 몹 예산 (5.2 → 8.6, 목표 10): 24 → 31
# 22층 몹 예산 (5.9 → 10.1, 목표 10): 51 → 63
# 29층 몹 예산 (18.4 → 12.0, 목표 10): 54 → 44
# 3층 엘리트 오크 족장 공격력 (44.6 → 25.6, 목표 14) · **다이얼 범위 끝, 목표에 못 닿음**: 10 → 3
# 6층 보스 리치 왕 공격력 (43.0 → 18.7, 목표 18): 10 → 5
# 9층 엘리트 철갑 대장 공격력 (21.9 → 12.8, 목표 14): 9 → 4
# 12층 보스 검은 서의 대마법사 공격력 (5.9 → 19.1, 목표 18): 11 → 16
# 15층 엘리트 룬 기사단장 공격력 (27.4 → 20.5, 목표 14) · **다이얼 범위 끝, 목표에 못 닿음**: 10 → 3
# 18층 보스 눈먼 왕 공격력 (11.4 → 15.6, 목표 18) · **다이얼 범위 끝, 목표에 못 닿음**: 12 → 30
# 21층 엘리트 태엽 집행관 공격력 (22.1 → 15.0, 목표 14): 14 → 10
# 27층 엘리트 거울 군주 공격력 (24.9 → 14.9, 목표 14): 12 → 7
python tools/bal.py set curve.ActAtkX[0] 1.55
python tools/bal.py set curve.AtkFixMul[1] 1.75
python tools/bal.py set curve.AtkFixMul[2] 1.65
python tools/bal.py set curve.AtkFixMul[3] 1.25
python tools/bal.py set stage.1.budget 22
python tools/bal.py set stage.2.budget 30
python tools/bal.py set stage.4.budget 43
python tools/bal.py set stage.5.budget 24
python tools/bal.py set stage.7.budget 19
python tools/bal.py set stage.10.budget 64
python tools/bal.py set stage.11.budget 61
python tools/bal.py set stage.13.budget 31
python tools/bal.py set stage.22.budget 63
python tools/bal.py set stage.29.budget 44
python tools/bal.py set orc_chief.atk 3
python tools/bal.py set lich.atk 5
python tools/bal.py set iron_captain.atk 4
python tools/bal.py set archmage.atk 16
python tools/bal.py set rune_lord.atkL 3
python tools/bal.py set blindking.atkL 30
python tools/bal.py set winder.atkL 10
python tools/bal.py set mirrorlord.atkL 7
