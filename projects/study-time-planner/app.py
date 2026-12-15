import streamlit as st
import matplotlib.pyplot as plt
import numpy as np
import pandas as pd

# =========================
# 0. 기본 설정
# =========================
plt.rcParams["font.family"] = "Malgun Gothic"   # Windows 한글 폰트
plt.rcParams["axes.unicode_minus"] = False

st.set_page_config(
    page_title="AI 학습 컨설팅",
    page_icon="🚀",
    layout="centered"
)

# =========================
# 1. 제목
# =========================
st.title("🚀 AI 학습 컨설팅")
st.subheader("확률과 통계 기반 학습 시간 최적 배분 알고리즘")

st.write(
    "과목별 중요도, 시험까지 남은 기간, 현재 점수와 목표 점수의 차이, "
    "최근 진단 평가의 손실 점수율을 바탕으로 학습 시간을 확률적으로 배분합니다."
)

st.divider()

# =========================
# 2. 기본 입력
# =========================
st.markdown("### 🕒 1. 가용 시간 및 과목 수 설정")

col1, col2 = st.columns(2)

with col1:
    total_available_time = st.number_input(
        "오늘 가용 시간 (시간)",
        min_value=0.5,
        value=3.0,
        step=0.5
    )

with col2:
    num_subjects = st.number_input(
        "오늘 공부할 과목 수",
        min_value=1,
        max_value=10,
        value=3,
        step=1
    )

st.divider()

# =========================
# 3. 과목별 입력
# =========================
st.markdown("### 📚 2. 과목별 세부 정보 입력")

subjects = []
importance = []
d_days = []
current_scores = []
target_scores = []
diagnostic_total_scores = []
diagnostic_earned_scores = []

for i in range(int(num_subjects)):
    st.markdown(f"#### 과목 {i + 1}")

    c1, c2, c3 = st.columns([2, 1, 1])

    with c1:
        name = st.text_input(
            "과목 이름",
            value=f"과목{i + 1}",
            key=f"name_{i}"
        )

    with c2:
        imp = st.number_input(
            "중요도 (1~5)",
            min_value=1.0,
            max_value=5.0,
            value=3.0,
            step=1.0,
            key=f"imp_{i}"
        )

    with c3:
        dday = st.number_input(
            "D-Day (일)",
            min_value=0,
            value=14,
            step=1,
            key=f"dday_{i}"
        )

    c4, c5 = st.columns(2)

    with c4:
        current = st.number_input(
            "현재 점수",
            min_value=0.0,
            max_value=100.0,
            value=70.0,
            step=1.0,
            key=f"current_{i}"
        )

    with c5:
        target = st.number_input(
            "목표 점수",
            min_value=0.0,
            max_value=100.0,
            value=85.0,
            step=1.0,
            key=f"target_{i}"
        )

    c6, c7 = st.columns(2)

    with c6:
        diagnostic_total = st.number_input(
            "최근 진단 총 배점",
            min_value=1.0,
            max_value=300.0,
            value=100.0,
            step=1.0,
            key=f"diagnostic_total_{i}"
        )

    with c7:
        diagnostic_earned = st.number_input(
            "최근 진단 획득 점수",
            min_value=0.0,
            max_value=300.0,
            value=70.0,
            step=1.0,
            key=f"diagnostic_earned_{i}"
        )

    subjects.append(name)
    importance.append(imp)
    d_days.append(dday)
    current_scores.append(current)
    target_scores.append(target)
    diagnostic_total_scores.append(diagnostic_total)
    diagnostic_earned_scores.append(diagnostic_earned)

st.divider()

# =========================
# 4. 시간 배분 함수
# =========================
def allocate_time_with_cap(weights, total_time, max_time):
    """
    가중치에 따라 학습 시간을 배분하되,
    한 과목당 최대 효율 시간을 넘지 않도록 제한하는 함수
    """

    n = len(weights)
    final_times = [0.0] * n
    active = set(range(n))
    remaining_time = total_time

    while active and remaining_time > 1e-8:
        active_weight_sum = sum(weights[i] for i in active)

        if active_weight_sum <= 0:
            equal_time = remaining_time / len(active)

            for i in active:
                add_time = min(equal_time, max_time - final_times[i])
                final_times[i] += add_time

            break

        over_cap_subjects = []

        for i in active:
            allocated = remaining_time * (weights[i] / active_weight_sum)

            if final_times[i] + allocated >= max_time:
                over_cap_subjects.append(i)

        if not over_cap_subjects:
            for i in active:
                allocated = remaining_time * (weights[i] / active_weight_sum)
                final_times[i] += allocated

            remaining_time = 0
            break

        used_time = 0

        for i in over_cap_subjects:
            add_time = max_time - final_times[i]
            final_times[i] += add_time
            used_time += add_time
            active.remove(i)

        remaining_time -= used_time

    leftover_time = max(0.0, total_time - sum(final_times))

    return final_times, leftover_time


# =========================
# 5. 계산 실행
# =========================
if st.button("🎯 최적화된 시간표 계산하기", use_container_width=True):

    weights = []
    urgency_values = []
    weakness_values = []
    loss_rates = []
    efficiencies = []
    score_gaps = []

    input_error = False

    for i in range(len(subjects)):
        if diagnostic_earned_scores[i] > diagnostic_total_scores[i]:
            st.error(
                f"{subjects[i]}의 획득 점수가 총 배점보다 큽니다. "
                "최근 진단 획득 점수를 다시 입력해주세요."
            )
            input_error = True

    if not input_error:
        for i in range(len(subjects)):
            # 1. 시험이 가까울수록 커지는 긴급도
            urgency = 1 + (14 / (d_days[i] + 1))

            # 2. 목표 점수와 현재 점수 차이
            score_gap = max(target_scores[i] - current_scores[i], 0)

            # 3. 점수 차이가 클수록 커지는 부족도
            weakness = 1 + (score_gap / 20)

            # 4. 최근 진단 평가 기준 손실 점수율
            lost_score = diagnostic_total_scores[i] - diagnostic_earned_scores[i]
            loss_rate = lost_score / diagnostic_total_scores[i]

            # 5. 손실 점수율과 점수 차이를 이용한 1시간당 예상 향상점수 자동 추정
            gap_factor = np.clip(score_gap / 30, 0.3, 1.5)
            efficiency = (0.5 + loss_rate * 4) * gap_factor

            # 6. 최종 가중치
            weight = importance[i] * urgency * weakness * efficiency

            urgency_values.append(urgency)
            weakness_values.append(weakness)
            loss_rates.append(loss_rate)
            efficiencies.append(efficiency)
            score_gaps.append(score_gap)
            weights.append(weight)

        total_weight = sum(weights)

        if total_weight <= 0:
            st.error("가중치 합이 0입니다. 입력값을 다시 확인해주세요.")
        else:
            probabilities = [w / total_weight for w in weights]

            MAX_EFFICIENT_TIME = 2.0

            final_times, leftover_time = allocate_time_with_cap(
                weights,
                total_available_time,
                MAX_EFFICIENT_TIME
            )

            expected_gains = []
            expected_scores = []

            for i in range(len(subjects)):
                gain = final_times[i] * efficiencies[i]

                if target_scores[i] > current_scores[i]:
                    expected_score = min(current_scores[i] + gain, target_scores[i])
                else:
                    expected_score = min(current_scores[i] + gain, 100)

                expected_gains.append(gain)
                expected_scores.append(expected_score)

            st.session_state["result"] = {
                "subjects": subjects,
                "importance": importance,
                "d_days": d_days,
                "current_scores": current_scores,
                "target_scores": target_scores,
                "diagnostic_total_scores": diagnostic_total_scores,
                "diagnostic_earned_scores": diagnostic_earned_scores,
                "loss_rates": loss_rates,
                "score_gaps": score_gaps,
                "urgency_values": urgency_values,
                "weakness_values": weakness_values,
                "efficiencies": efficiencies,
                "weights": weights,
                "probabilities": probabilities,
                "final_times": final_times,
                "expected_gains": expected_gains,
                "expected_scores": expected_scores,
                "leftover_time": leftover_time,
                "total_available_time": total_available_time,
                "max_efficient_time": MAX_EFFICIENT_TIME
            }


# =========================
# 6. 결과 출력
# =========================
if "result" in st.session_state:
    result = st.session_state["result"]

    st.success(
        f"분석 완료! 총 {result['total_available_time']:.1f}시간 기준 최적 배분 결과입니다."
    )

    result_df = pd.DataFrame({
        "과목": result["subjects"],
        "중요도": result["importance"],
        "D-Day": result["d_days"],
        "현재 점수": result["current_scores"],
        "목표 점수": result["target_scores"],
        "점수 차이": np.round(result["score_gaps"], 1),
        "진단 총 배점": result["diagnostic_total_scores"],
        "진단 획득 점수": result["diagnostic_earned_scores"],
        "손실 점수율(%)": np.round(np.array(result["loss_rates"]) * 100, 1),
        "긴급도": np.round(result["urgency_values"], 2),
        "부족도": np.round(result["weakness_values"], 2),
        "1시간당 예상 향상점수": np.round(result["efficiencies"], 2),
        "가중치": np.round(result["weights"], 2),
        "배분 확률(%)": np.round(np.array(result["probabilities"]) * 100, 1),
        "추천 시간": np.round(result["final_times"], 2),
        "기대 향상점수": np.round(result["expected_gains"], 2),
        "예상 점수": np.round(result["expected_scores"], 1)
    })

    st.markdown("### 📝 추천 공부 시간 및 기대 점수")
    st.dataframe(result_df, use_container_width=True)

    if result["leftover_time"] > 0:
        st.warning(
            f"한 과목당 최대 효율 시간을 {result['max_efficient_time']}시간으로 제한했기 때문에 "
            f"{result['leftover_time']:.1f}시간이 남았습니다. "
            "이 시간은 휴식, 오답 정리, 복습 시간으로 사용하는 것이 적절합니다."
        )

    st.divider()

    # =========================
    # 7. 과목별 해석
    # =========================
    st.markdown("### 📌 과목별 추천 해석")

    for i in range(len(result["subjects"])):
        st.info(
            f"**{result['subjects'][i]}**: "
            f"{result['final_times'][i]:.1f}시간 공부 추천 → "
            f"손실 점수율 {result['loss_rates'][i] * 100:.1f}%, "
            f"기대 향상점수 {result['expected_gains'][i]:.1f}점, "
            f"예상 점수 {result['expected_scores'][i]:.1f}점"
        )

    st.divider()

    # =========================
    # 8. 시각화
    # =========================
    st.markdown("### 📊 시각화")

    tab1, tab2, tab3, tab4 = st.tabs(
        ["시간 배분 비율", "배분 확률", "손실 점수율", "기대 향상점수"]
    )

    with tab1:
        fig1, ax1 = plt.subplots(figsize=(5, 5))

        ax1.pie(
            result["final_times"],
            labels=result["subjects"],
            autopct="%1.1f%%",
            startangle=140
        )

        ax1.set_title("과목별 추천 공부 시간 비율")
        st.pyplot(fig1)

    with tab2:
        fig2, ax2 = plt.subplots(figsize=(6, 4))

        ax2.bar(
            result["subjects"],
            np.array(result["probabilities"]) * 100
        )

        ax2.set_title("과목별 배분 확률")
        ax2.set_xlabel("과목")
        ax2.set_ylabel("배분 확률 (%)")

        st.pyplot(fig2)

    with tab3:
        fig3, ax3 = plt.subplots(figsize=(6, 4))

        ax3.bar(
            result["subjects"],
            np.array(result["loss_rates"]) * 100
        )

        ax3.set_title("과목별 손실 점수율")
        ax3.set_xlabel("과목")
        ax3.set_ylabel("손실 점수율 (%)")

        st.pyplot(fig3)

    with tab4:
        fig4, ax4 = plt.subplots(figsize=(6, 4))

        ax4.bar(
            result["subjects"],
            result["expected_gains"]
        )

        ax4.set_title("과목별 기대 향상점수")
        ax4.set_xlabel("과목")
        ax4.set_ylabel("기대 향상점수")

        st.pyplot(fig4)

    st.divider()

    # =========================
    # 9. 확률과 통계 해석
    # =========================
    st.markdown("### 📐 확률과 통계적 해석")

    st.markdown(
        """
        이 프로그램은 과목별 학습 필요도를 하나의 가중치로 계산한 뒤,
        전체 가중치에서 각 과목이 차지하는 비율을 구해 학습 시간을 배분합니다.

        **사용한 계산식**

        - 긴급도 = 1 + 14 / (D-Day + 1)
        - 점수 차이 = 목표 점수 - 현재 점수
        - 부족도 = 1 + 점수 차이 / 20
        - 손실 점수율 = (최근 진단 총 배점 - 최근 진단 획득 점수) / 최근 진단 총 배점
        - 1시간당 예상 향상점수 = (0.5 + 손실 점수율 × 4) × 점수 차이 보정값
        - 가중치 = 중요도 × 긴급도 × 부족도 × 1시간당 예상 향상점수
        - 배분 확률 = 과목별 가중치 / 전체 가중치 합
        - 추천 시간 = 전체 가용 시간 × 배분 확률
        - 기대 향상점수 = 추천 시간 × 1시간당 예상 향상점수

        단순히 문제 개수만 사용하는 방식은 문제 난이도와 배점을 반영하지 못한다는 한계가 있습니다.
        따라서 이 모델은 최근 진단 평가에서 잃은 점수의 비율인 손실 점수율을 활용하여
        과목별 취약도를 수치화했습니다.

        손실 점수율이 높을수록 해당 과목에서 개선할 여지가 크다고 판단하고,
        목표 점수까지의 차이와 함께 반영하여 학습 시간 배분 확률을 계산합니다.
        """
    )

    st.divider()

    # =========================
    # 10. 실제 결과 비교
    # =========================
    st.markdown("### 🔍 실제 결과 비교")

    compare = st.checkbox("실제 공부 결과를 입력해서 추천 결과와 비교하기")

    if compare:
        actual_times = []
        actual_scores = []

        for i in range(len(result["subjects"])):
            st.markdown(f"#### {result['subjects'][i]} 실제 결과")

            c1, c2 = st.columns(2)

            with c1:
                actual_time = st.number_input(
                    f"{result['subjects'][i]} 실제 공부 시간",
                    min_value=0.0,
                    value=float(round(result["final_times"][i], 1)),
                    step=0.5,
                    key=f"actual_time_{i}"
                )

            with c2:
                actual_score = st.number_input(
                    f"{result['subjects'][i]} 실제 점수",
                    min_value=0.0,
                    max_value=100.0,
                    value=float(round(result["expected_scores"][i], 1)),
                    step=1.0,
                    key=f"actual_score_{i}"
                )

            actual_times.append(actual_time)
            actual_scores.append(actual_score)

        time_errors = [
            actual_times[i] - result["final_times"][i]
            for i in range(len(result["subjects"]))
        ]

        score_errors = [
            actual_scores[i] - result["expected_scores"][i]
            for i in range(len(result["subjects"]))
        ]

        compare_df = pd.DataFrame({
            "과목": result["subjects"],
            "추천 시간": np.round(result["final_times"], 2),
            "실제 공부 시간": actual_times,
            "시간 차이": np.round(time_errors, 2),
            "예상 점수": np.round(result["expected_scores"], 1),
            "실제 점수": actual_scores,
            "점수 차이": np.round(score_errors, 1)
        })

        st.dataframe(compare_df, use_container_width=True)

        mean_abs_score_error = np.mean(np.abs(score_errors))

        st.info(
            f"예상 점수와 실제 점수의 평균 절대 오차는 "
            f"**{mean_abs_score_error:.2f}점**입니다."
        )

        st.markdown(
            """
            평균 절대 오차가 작을수록 모델의 예측이 실제 결과와 가깝다고 볼 수 있습니다.
            반대로 오차가 크다면 손실 점수율 반영 방식, 중요도, 부족도 계산식을 수정하여
            모델을 개선할 수 있습니다.
            """
        )