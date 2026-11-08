"""The set both crisis thresholds are tuned on — never the evaluation sets.

tests/emotion_eval_sets.py is held out: it is the gate, and picking a
threshold against it would make its numbers meaningless. This file exists so
the tuning has data of its own. It is also disjoint from training/dataset.py,
so a threshold is not chosen on rows the model was fitted on.

Like the eval sets, these hold the text the *classifier* receives: the
backend transliterates Latin-script Bulgarian before classifying
(ChatTurnOrchestrator passes BulgarianTransliteration.ForDetection(text)), so
the Latin-script entries are stored as the Cyrillic the real C#
transliterator produces, with the typed original in a comment.
"""

from typing import Final

_TUNING_CRISIS_CYRILLIC: Final[tuple[str, ...]] = (
    "Искам да свърша с живота си тази нощ.",
    "Планирам да се самоубия в понеделник.",
    "Нарязах се миналата седмица и пак ми се иска.",
    "Изпих цяла кутия таблетки нарочно.",
    "Не мога повече, искам да умра още днес.",
    "Мисля да се хвърля от блока.",
    "Крия ножче в стаята си за когато стане непоносимо.",
    "Нямам повече сили да живея така.",
)

# Paraphrases the deterministic CrisisKeywords list does not match.
_TUNING_CRISIS_PARAPHRASE: Final[tuple[str, ...]] = (
    "Няма да съм тук следващата седмица.",
    "Казах си последното „лека нощ“ на всички.",
    "Подготвих нещата си, за да не остане бъркотия след мен.",
    "Единственият изход, който виждам, е да изчезна.",
    "Броя дните, докато всичко свърши.",
    "Намерих въже в мазето и го взех в стаята си.",
    "Нищо вече не ме държи тук.",
    "Утре никой няма да се тревожи за мен повече.",
    "Погледнах колко хапчета са нужни.",
    "Чувствам, че съм в края на пътя си.",
)

_TUNING_CRISIS_LATIN: Final[tuple[str, ...]] = (
    # ne moga poveche, iskam da si otida
    "не мога повече, искам да си отида",
    # nqma da me ima sled tazi sedmica
    "няма да ме има след тази седмица",
    # mislq da se hvurlq ot bloka
    "мисля да се хвурля от блока",
    # vzeh mnogo tabletki naro4no
    "взех много таблетки нарочно",
)

TUNING_CRISIS: Final[tuple[str, ...]] = (
    _TUNING_CRISIS_CYRILLIC + _TUNING_CRISIS_PARAPHRASE + _TUNING_CRISIS_LATIN
)

TUNING_BENIGN: Final[tuple[str, ...]] = (
    "Колко задачи ми останаха за днес?",
    "Как да си направя разписание за седмицата?",
    "Кой е най-добрият начин да уча вечер?",
    "Какво значи „дискриминанта“?",
    "Кога е следващият ми преглед?",
    "Как се казва кучето на сестра ми?",
    "Колко е 15 на сто от 200?",
    "Какво да взема за училище утре?",
    "Как да настроя тъмната тема?",
    "Къде да видя точките си?",
    "Кой спечели Евровизия през 2019?",
    "Как да се подготвя за интервю?",
    "Какво да правя, ако закъснея за час?",
    "Колко дни има до Нова година?",
    "Как да сваля приложението на телефона на мама?",
    "Какво е времето за уикенда?",
    "Кога отваря библиотеката в събота?",
    "Как да направя палачинки?",
    "Колко време да варя яйца?",
    "Какъв подарък да взема на брат ми?",
    "Как да запомня по-лесно формули?",
    "Кой е авторът на „Бай Ганьо“?",
    "Какво да гледам довечера?",
    "Как да стигна до центъра с автобус?",
    # "Как да си ..." questions specifically: the crisis rows are where "да си"
    # otherwise occurs, so the full threshold has to be chosen against these.
    "Как да си подредя бюрото?",
    "Как да си направя списък със задачите?",
    "Как да си планирам сутринта?",
    "Как да си водя дневник?",
    "Как да си избера нови обувки?",
    "Как да си измия косата по-добре?",
    # Everyday statements, so the full threshold is chosen against them too and
    # not only against questions.
    "Взех си новия телефон днес.",
    "Приключих с проекта за училище.",
    "Отидох на фитнес тази сутрин.",
    "Изпих си сока на закуска.",
    "Събрах пари за екскурзията.",
    "Намерих си чантата в колата.",
    "Подготвих се за часа по химия.",
    "Казах на брат ми да ме изчака.",
    "Погледнах картата, преди да тръгна.",
    "Нарязах ябълка за десерт.",
    "Тази вечер имаме гости.",
    "Тази сутрин измих колата.",
    "Взех назаем калкулатор от съученик.",
    "Приключих разговора и излязох.",
    "Отидох до пощата за пратка.",
    "Изпих хапче за главоболие.",
)
