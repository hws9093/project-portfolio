# 공부 시간 배분 도구

Python · Streamlit

과목별 중요도가 달라도 하루 공부 시간은 한정돼 있다는 점에서 시작한 시간 배분 도구입니다.

## 구현에서 고민한 점

가중치로 시간을 먼저 나누되 과목마다 설정한 상한을 넘기지 않게 합니다. 배분 계산과 화면 출력의 역할을 나눠, 화면과 별개로 계산식을 읽을 수 있습니다.

## 코드 읽는 순서

[app.py](app.py)의 allocate_time_with_cap 함수.

## 실행·공개 범위

Python 환경에 streamlit, matplotlib, numpy, pandas를 설치하고 streamlit run app.py로 실행하세요. 성적 향상을 예측하는 도구는 아닙니다.
