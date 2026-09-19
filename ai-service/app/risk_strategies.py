"""Preventive-strategy text handed back alongside a risk-predictor category —
one snippet per app.risk_predictor_labels.RISK_CATEGORIES entry, in the same
register risk_prediction_config's strategies use: Bulgarian, plain language,
second person, one concrete thing to do rather than a diagnosis to sit with.
"""

from typing import Final

STRATEGIES: Final[dict[str, str]] = {
    "stable": (
        "Показателите ти изглеждат стабилни през последните седмици. Продължавай "
        "със същото — редовният дневник и довършените задачи са това, което "
        "държи нещата така."
    ),
    "elevated_risk": (
        "Желанието, настроението или изпълнението на задачите ти се движат в "
        "по-трудна посока напоследък. Довърши поне една малка задача днес и "
        "сподели как се чувстваш с човек, на когото имаш доверие — преди "
        "седмицата да стане по-тежка."
    ),
    "high_risk": (
        "Няколко показателя сочат в тревожна посока едновременно. Свържи се с "
        "довереник или специалист днес, дори само с кратко съобщение — не чакай "
        "седмицата да отмине сама по себе си."
    ),
}
