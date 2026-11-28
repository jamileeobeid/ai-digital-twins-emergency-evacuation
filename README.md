<div align="center">

# EvacTwin

### AI-Driven Digital Twin for Emergency Evacuation and Safety Analysis

*Senior Development Project · Rochester Institute of Technology, Dubai · 2026–2027*

![Unity](https://img.shields.io/badge/Unity-6.3_LTS-black?logo=unity)
![C#](https://img.shields.io/badge/C%23-simulation-239120?logo=csharp)
![Python](https://img.shields.io/badge/Python-AI_models-3776AB?logo=python&logoColor=white)
![React](https://img.shields.io/badge/React-dashboard-61DAFB?logo=react&logoColor=black)
![Status](https://img.shields.io/badge/status-prototype-orange)

</div>

---

**Team:** Jamile Obeid · Ala'a Al Zein · Dimash Aidarbek · Yazan Irshaid<br>
**Mentor:** Dr. Ahmed Mustafa

---

EvacTwin simulates what-if fire evacuations of the RIT Dubai campus in Unity, collects data through
virtual sensors, and uses AI models to recommend evidence-backed improvements on a web dashboard.

## How it works

```
Campus model ──► 3D simulation ──► Virtual sensors ──► AI analysis ──► Dashboard
```

- **Scenario setup:** users choose the fire origin, number of occupants and blocked exits.
- **3D evacuation simulation:** simulated occupants evacuate a 3D model of the campus in Unity,
  routing around fire and blocked exits.
- **Virtual sensors:** occupant movement, speed and exit usage are recorded inside the simulation,
  with no physical IoT hardware.
- **AI analysis:** several AI models are compared on data from many scenarios to identify bottlenecks,
  congested routes and ineffective exit signage.
- **Recommendations with evidence:** each suggested change is re-simulated, and the before-and-after
  results are shown on a dashboard with congestion heatmaps, charts and KPIs.

## Research questions

1. Which AI models, trained on data from multiple what-if fire scenarios, most accurately identify
   evacuation risks such as obstacles, congested routes and ineffective exit sign placement?
2. Do the system's recommended changes to routes, layouts and signage measurably improve evacuation
   performance when re-simulated?
3. Does presenting recommendations in plain language, together with the simulation evidence behind them,
   help non-expert users make faster and more accurate safety decisions without over-relying on the AI?
