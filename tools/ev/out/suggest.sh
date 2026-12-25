#!/usr/bin/env bash
# tools/ev suggest 가 만든 수정안 (견습 기사 기준, 규칙 커밋 3de1ffb). 아직 적용되지 않았다. 컨펌 뒤 프로젝트 루트에서 실행.
# 전제(가정): 모든 캐릭터 체력=50  ← 이 값들은 아래 명령에 들어 있지 않다
set -eu
# 1막 일반 몹 공격 배수 (일반층 평균 0.7 → 3.1, 목표 3): 0.55 → 0.95
# 4막 일반 몹 공격 배수 (일반층 평균 5.7 → 1.6, 목표 3): 1.1 → 0.7
# 5막 일반 몹 공격 배수 (일반층 평균 11.2 → 5.8, 목표 5): 1.2 → 0.95
# 3층 엘리트 오크 족장 공격력 (24.8 → 18.2, 목표 5) · **다이얼 범위 끝, 목표에 못 닿음**: 10 → 7
# 6층 보스 리치 왕 공격력 (17.4 → 8.9, 목표 8): 10 → 7
# 9층 엘리트 철갑 대장 공격력 (8.8 → 5.7, 목표 5): 9 → 7
# 12층 보스 검은 서의 대마법사 공격력 (5.1 → 5.9, 목표 8): 11 → 12
# 15층 엘리트 룬 기사단장 공격력 (7.9 → 6.4, 목표 5): 10 → 7
# 27층 엘리트 거울 군주 공격력 (13.7 → 13.6, 목표 8) · **다이얼 범위 끝, 목표에 못 닿음**: 12 → 9
python tools/bal.py set curve.ActAtkX[0] 0.95
python tools/bal.py set curve.AtkFixMul[3] 0.7
python tools/bal.py set curve.AtkFixMul[4] 0.95
python tools/bal.py set orc_chief.atk 7
python tools/bal.py set lich.atk 7
python tools/bal.py set iron_captain.atk 7
python tools/bal.py set archmage.atk 12
python tools/bal.py set rune_lord.atkL 7
python tools/bal.py set mirrorlord.atkL 9
