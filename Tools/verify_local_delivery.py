"""Reproducible local-model, character-voice and recorded-speech delivery checks."""
import argparse,io,json,time,wave,statistics
from collections import Counter
from pathlib import Path
import requests

def main():

    parser=argparse.ArgumentParser(description='Local-only delivery smoke test. Writes answers for factual review; never selects a cloud provider.')
    parser.add_argument('--output',type=Path,required=True,help='New evidence folder; existing results are never overwritten')
    parser.add_argument('--interruptions',type=int,default=12,help='Repeated interrupted-turn recovery checks (0 to 50)')
    args=parser.parse_args()
    if not 0 <= args.interruptions <= 50:parser.error('--interruptions must be between 0 and 50')
    ROOT=Path(__file__).resolve().parents[1]
    OUT=args.output.resolve()
    OUT.mkdir(parents=True,exist_ok=False)
    s=requests.Session()
    config=s.get('http://127.0.0.1:5000/conversation/config',timeout=4).json()
    assert config['provider']=='local' and config['answer_engine']=='ollama' and not config['cloud_answers'],config
    cases=[
    ('classroom','Why is the sky blue?'),('classroom','Why does the Moon have phases?'),('classroom','Does Earth’s shadow cause the phases of the Moon?'),
    ('classroom','How does gravity keep planets in orbit?'),('classroom','Why do seasons change?'),('classroom','What is the difference between mass and weight?'),
    ('classroom','How do plants make food from sunlight?'),('classroom','How is a plant cell different from an animal cell?'),('classroom','What does DNA do?'),
    ('classroom','How does an electric circuit work?'),('classroom','Why is water polar?'),('classroom','Why does sleeping help me learn?'),
    ('classroom','Explain the Pythagorean theorem using a 3-4-5 triangle.'),('classroom','How many planets are in the Solar System?'),
    ('classroom','Show me the Earth model'),('classroom','Show me a DNA model'),('classroom','Show me an Eiffel Tower model'),
    ('ancient_rome','How did Roman aqueducts carry water without electric pumps?'),('ancient_rome','What was the Forum used for?'),
    ('ancient_rome','When did the Colosseum open?'),('ancient_rome','Are these fighters real people from ancient Rome?'),
    ('ancient_rome','How did Roman citizens buy food?'),('ancient_rome','Are the Egyptian pyramids Roman buildings?'),
    ('museum','What is the Rosetta Stone and why does it matter?'),('museum','Who carved the Rosetta Stone?'),
    ('museum','Was Gutenberg the first person in the world to invent printing?'),('museum','What did the Antikythera Mechanism do?'),
    ('museum','Are the objects in this museum physical originals?'),('museum','What do we know about the missing arms of Venus de Milo?'),
    ('museum','What should I notice in a painting?'),('museum','Show me the Rosetta Stone'),
    ('cafe','How do I order a coffee politely?'),('cafe','I feel nervous introducing myself. What can I say?'),
    ('cafe','Give me two things I can say to a new classmate.'),('cafe','I do not drink coffee. What else can I order?'),
    ('cafe','Can you actually charge my bank card?'),('cafe','Help me practice an interview.'),
    ('general_assistant','What should I do here?'),('museum','How do I get started?'),('general_assistant','Who are you?'),
    ('classroom','Take me to the museum'),('cafe','Stay here and explain what an atom is.'),
    ('general_assistant','Suggest a twenty-minute study routine with a short break.'),
    ('classroom','What is this?'),('classroom','whats this'),('museum','What am I looking at?'),
    ('classroom','What is the exact name of the first person ever to count the stars?'),
    ('cafe','My friend is quiet. Give me a friendly way to include them without pressure.'),
    ]
    rows=[]
    for i,(world,q) in enumerate(cases):
        body=dict(query=q,scenario=world)
        if q=='whats this':body.update(object_name='Earth',object_description='The NASA Earth model shows our planet’s surface. Earth is the third planet from the Sun.')
        started=time.perf_counter();first=None;reply=None
        try:
            with s.post('http://127.0.0.1:5000/chat/stream',json=body,stream=True,timeout=45) as r:
                r.raise_for_status()
                for raw in r.iter_lines(chunk_size=1):
                    if not raw:continue
                    p=json.loads(raw)
                    if p['event']=='error':raise RuntimeError(p['text'])
                    if first is None and p['event'] in ('delta','done'):first=round(1000*(time.perf_counter()-started))
                    if p['event']=='done':reply=p['result']
            assert reply and reply['response'].strip() and not reply.get('cloud_answer',False)
            if not q.lower().startswith(('show','take me')):assert not reply.get('next_scenario')
            if 'Eiffel Tower' in q:assert reply['action']!='show_model'
            rows.append(dict(world=world,query=q,first_ms=first,total_ms=round(1000*(time.perf_counter()-started)),**reply))
            print(i+1,reply['response_source'],rows[-1]['total_ms'],flush=True)
        except Exception as e:rows.append(dict(world=world,query=q,error=str(e)));print(i+1,str(e),flush=True)
        (OUT/'local-answers.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2),encoding='utf-8')

    interruptions=[]
    for cycle in range(args.interruptions):
        with s.post('http://127.0.0.1:5000/chat/stream',json={
            'query':'Say a short sentence about meeting a friend.','scenario':'cafe'},stream=True,timeout=35) as response:
            response.raise_for_status()
            for line in response.iter_lines(chunk_size=1):
                if line and json.loads(line).get('event')=='delta':break
        started=time.perf_counter()
        response=s.post('http://127.0.0.1:5000/chat/stream',json={
            'query':'Reply with the single word Ready.','scenario':'general_assistant'},timeout=35)
        response.raise_for_status()
        packets=[json.loads(line) for line in response.text.splitlines() if line]
        result=next(packet['result'] for packet in packets if packet['event']=='done')
        elapsed=round(1000*(time.perf_counter()-started))
        assert result['response_source']=='ollama' and elapsed<8000 and not result.get('cloud_answer',False)
        interruptions.append(dict(cycle=cycle+1,recovery_ms=elapsed,source=result['response_source']))
        (OUT/'interruptions.json').write_text(json.dumps(interruptions,indent=2),encoding='utf-8')
        print('Interrupted turn recovered',cycle+1,elapsed,flush=True)
    voices=[]
    characters=json.loads((ROOT/'Assets/Resources/LumenCharacterIdentities.json').read_text(encoding='utf-8-sig'))
    for person in characters['characters']:
        label=person['neuralVoice']
        started=time.perf_counter()
        r=s.post('http://127.0.0.1:5000/speech/synthesize',json={'text':'Welcome to Lumen. Ask a question and let us explore together.','speaker':label},timeout=20)
        r.raise_for_status()
        # Either local engine: Kokoro (natural, preferred) or Piper (fallback on slower PCs).
        engine=r.headers.get('X-Lumen-Speech-Engine')
        assert engine in ('kokoro','piper'),engine
        (OUT/f'voice-{label}.wav').write_bytes(r.content)
        with wave.open(io.BytesIO(r.content),'rb') as wav:
            voices.append(dict(character=person['name'],voice=label,engine=engine,kokoro_voice=r.headers.get('X-Lumen-Voice',''),ms=round(1000*(time.perf_counter()-started)),rate=wav.getframerate(),duration=round(wav.getnframes()/wav.getframerate(),2)))
    (OUT/'local-voices.json').write_text(json.dumps(voices,indent=2))
    for file in (ROOT/'Assets/StreamingAssets/Verification').glob('*.wav'):
        t=time.perf_counter();r=s.post('http://127.0.0.1:5000/transcribe',data=file.read_bytes(),headers={'Content-Type':'audio/wav'},timeout=40)
        r.raise_for_status();(OUT/(file.stem+'.json')).write_text(json.dumps(dict(total_ms=round((time.perf_counter()-t)*1000),**r.json()),indent=2))
    valid=[r for r in rows if 'error' not in r]
    times=sorted(r['total_ms'] for r in valid if r.get('response_source')=='ollama')
    summary=dict(prompt_count=len(rows),protocol_passes=len(valid),errors=[r for r in rows if 'error' in r],
        provider=config['provider'],model=config['model'],response_sources=dict(Counter(r.get('response_source','error') for r in rows)),
        ollama_median_ms=round(statistics.median(times)) if times else None,
        ollama_p95_ms=times[min(len(times)-1,int(len(times)*.95))] if times else None,
        voices=len(voices),interrupted_turn_recoveries=len(interruptions),semantic_review='Answers are saved for factual review. Successful requests do not prove all claims correct.')
    (OUT/'summary.json').write_text(json.dumps(summary,indent=2),encoding='utf-8')
    print(json.dumps(summary,indent=2),flush=True)
    return 1 if summary['errors'] else 0

if __name__=="__main__":
    raise SystemExit(main())
