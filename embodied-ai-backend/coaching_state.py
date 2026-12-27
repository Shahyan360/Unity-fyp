"""Bounded optional rehearsal progression; no grading or raw-answer retention."""
import re

# Spoken by the guide, who plays the other person. Each line is what that person
# says; the visitor simply answers, as they would in real life.
PROMPTS = {
    "interview": (
        "Okay, I'll be the interviewer. Thanks for coming in today! So, tell me a little about yourself.",
        "Great. Can you tell me about a time you solved a tricky problem, and how it turned out?",
        "Thanks, that's really helpful. Before we wrap up, do you have any questions for me?",
    ),
    "presentation": (
        "Imagine I'm your audience. Pick any topic you know well, and give me your opening in a few sentences.",
        "Nice start! Now give me one real example that makes your point clearer.",
        "Good. Now wrap it up in a sentence or two, and invite a question from the audience.",
    ),
    "conversation": (
        "Let's pretend we've just met at a friend's party. Hi! I don't think we've met. How do you know everyone here?",
        "Oh, nice! So what do you like doing when you're not working or studying?",
        "That sounds fun. Well, I'm going to grab a drink. It was really nice talking to you!",
    ),
}
TITLES = {"interview": "Job interview", "presentation": "Short talk", "conversation": "Meet someone new"}
COMPLETED = ("And that's the end of our practice. Well done for giving it a go! "
             "Want to try another one, or just keep exploring?")


def current(session):
    mode = session.coaching_mode
    turn = session.coaching_turn
    prompt = PROMPTS[mode][max(0, min(2, turn - 1))] if mode in PROMPTS else ""
    return {"mode": mode, "turn": turn, "prompt": prompt, "active": bool(mode), "completed": False}


def start(session, mode):
    if mode not in PROMPTS:
        raise ValueError("Unknown practice mode")
    session.coaching_mode, session.coaching_turn = mode, 1
    session.coaching_receipts.clear()
    return current(session)


def end(session):
    session.coaching_mode, session.coaching_turn = "", 0
    session.coaching_receipts.clear()
    return {"active": False, "completed": False, "mode": "", "turn": 0,
            "prompt": "No problem, we'll stop there. We can practise again whenever you like."}


def advance(session, query, turn_id):
    if turn_id in session.coaching_receipts:
        return dict(session.coaching_receipts[turn_id])
    if not session.coaching_mode:
        raise ValueError("No practice session is active")
    text = query.strip()
    if re.search(r"(?i)\b(stop|cancel|quit|end|leave) (?:the |this |our )?(?:practice|exercise|session)\b|\b(?:don't|do not) want (?:to practise|to practice|practice|social practice)\b", text) or text.lower().strip(".! ") in {"stop", "cancel", "no thanks", "not now"}:
        result = end(session)
    elif re.match(r"(?i)^(?:what|where|how|why|when|show|take me|go |walk |repeat|can you|could you)\b", text):
        result = current(session)
        result["reason"] = "Exploration, clarification or repeat request; practice did not advance."
    else:
        result = current(session)
        answered = result["prompt"]
        if session.coaching_turn >= len(PROMPTS[session.coaching_mode]):
            mode = session.coaching_mode
            end(session)
            result = {"mode": mode, "turn": 3, "active": False, "completed": True,
                      "prompt": COMPLETED}
        else:
            session.coaching_turn += 1
            result = current(session)
        result["answered_prompt"] = answered
    session.coaching_receipts[turn_id] = dict(result)
    while len(session.coaching_receipts) > 8:
        session.coaching_receipts.pop(next(iter(session.coaching_receipts)))
    return result
