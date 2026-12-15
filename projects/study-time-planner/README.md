# 공부 시간 배분 도구

과목별 중요도와 최대 공부 시간을 입력하면 총 사용 가능 시간 안에서 과목별 공부 시간을 나누는 실습입니다.

## 실행 방법

Python 가상환경에서 streamlit, matplotlib, numpy, pandas를 설치하고 이 폴더에서 streamlit run app.py를 실행하세요. 내 기록 대신 가상의 시간과 과목을 넣어서도 살펴볼 수 있습니다.

## 처음 볼 곳

[app.py](app.py)의 allocate_time_with_cap가 가중치와 과목별 상한으로 시간을 배분합니다. 점수나 성적이 오를 것을 예측하는 모델은 아닙니다.
