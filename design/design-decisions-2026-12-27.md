# Persistent medieval MMO — Design decisions

27 December 2026 · Consolidated decision record

The game is a persistent dark-fantasy medieval world inhabited by players and AI villagers. A character can learn a trade, build a household, shape the landscape and die. The people, possessions and obligations they leave behind remain part of the world.

**Decision rule.** Favour the deepest meaningful simulation that remains playable and practical to run on a shared server. This is the default for future design choices. The decisions below cover the systems actually discussed and selected.

## 1. World and interaction

- Physical objects persist in the world. Possession, location and access matter. A person who knows where goods are stored still needs a way into the building and a means of moving them.
- Players read the world through visible conditions, sound, speech, demonstrations and physical records. There are no floating character names, global chat, quest markers or scripted NPC dialogue menus.
- Players and villagers participate in the same trades, economies and institutions. Villagers can learn, teach, trade, testify, form guilds and practise religion.
- Time continues during a player's absence. A character's body, property and relationships remain exposed to events in the world.

## 2. Trades and professional identity

### Skills and occupations

Characters develop individual skills such as hammering, sawing, stitching and brewing. No fixed job selection prevents a character from combining skills or changing occupation. Villagers describe people according to the work they regularly see them perform.

Standard in-world role guides give players a direction to work towards. A guide describes a recognised occupation without making it a prerequisite for doing the work.

### Learning a trade

All three routes are available to players and villagers. They can be combined throughout a character's life.

| Route | What the learner does | What it costs or requires |
|---|---|---|
| Apprenticeship | Work under a player or villager, begin with basic labour and earn access to more closely guarded techniques | Time, useful service and the master's trust |
| Experimentation | Attempt a process independently, inspect the result and adjust the next attempt | Real materials, tools, time and the risk of waste |
| Trade knowledge | Study physical manuals, diagrams, notes or secrets obtained through purchase, exchange or theft | Access to the information and enough understanding to interpret it |

A master controls what they teach and share. Their refusal cannot prevent a learner from attempting the same work elsewhere.

### Reputation

Customers and merchants remember workmanship. Their accounts circulate through local conversation and may travel with them. Skilled craftspeople can display painted trade signs outside their workshops. Reputation depends on what people have seen and heard.

## 3. Knowledge, practice and player ability

Anyone with the necessary physical means can attempt a technique. A character does not need to unlock a recipe before trying it.

| Source of ability | Influence on the outcome |
|---|---|
| Player knowledge | Choosing a method, deciding what to inspect and interpreting the result |
| Player dexterity | Timing, positioning, rhythm, pressure and balance during an action |
| Character knowledge | Recognising materials, tools, signs of damage and subtle changes during processing |
| Character practice | Steadiness, consistency and the margin for error when performing a familiar action |

Learned knowledge helps a character estimate measurements, distinguish changes in temperature, recognise advanced techniques while watching others and diagnose mistakes. These capabilities give instruction value even when the player already understands the process.

An experienced player starting again after a death keeps their own understanding. The new character brings their own knowledge and physical experience. A stolen notebook can reveal a method without conferring the author's judgement or control.

## 4. Physical crafting and workstations

### Hybrid interaction

Tools, stock, components and workpieces exist in the shared world. The player physically obtains, moves and positions them. Engaging a workstation brings the viewpoint closer and gives finer control over hands, tools and materials.

At an anvil, this includes choosing the strike location, controlling force and rhythm, orienting the workpiece and adjusting the tool angle. Heat and the condition of the piece matter while the player works.

The character remains present in the workshop throughout. Other people can enter, speak, interrupt, move accessible stock or steal it. Workstation use grants no private instance or protection.

### Depth of interaction

Crafting sits between hands-on interaction and detailed material simulation. Preserve decisions that affect the result, including material choice, timing, treatment, shape and assembly. Compress repetitive labour where repetition adds no meaningful judgement.

Player input and character experience both influence physical actions. Practice widens the range of timing or movement that produces the intended result. It cannot correct a fundamentally unsuitable choice of material or design.

## 5. Workmanship and imperfections

Both physical imperfections and internal material properties persist in a finished object. Their effects interact during use.

| Aspect | What can vary | Consequence |
|---|---|---|
| Geometry | Curvature, thickness, shape and edge profile | Affects alignment, handling and contact |
| Assembly | Fit between parts, positioning and looseness | Affects movement and stability under load |
| Material condition | Hardness, brittleness, structural consistency and concealed weaknesses | Affects wear, resistance to damage and failure |
| Weight distribution | Amount and placement of material | Affects balance and control |
| Surface condition | Finish, visible damage and irregularities | Influences what an observer can detect and how the object handles |

A visible bend and a hidden weakness are different faults. A polished blade can fail under stress. A rough-looking blade can be dependable. A defect may only become apparent after repeated use or an unusually heavy load.

Players judge goods through inspection, handling, testing and the opinions of experienced craftspeople. Character knowledge improves interpretation. An item's appearance cannot guarantee its internal condition. There is no universal rarity colour or displayed quality grade that settles the question for the buyer.

## 6. Materials, batches and provenance

Materials vary within a category. Two pieces of timber from the same species or two batches of iron can behave differently because of their source, composition, handling and processing.

| Material | Relevant variation |
|---|---|
| Metal | Composition, impurities, internal structure and processing history |
| Timber | Growing conditions, grain, moisture, warping and decay |
| Leather | Animal condition, thickness, flexibility, treatment and storage |
| Stone and clay | Local formation, composition, structure and weathering |
| Agricultural produce | Soil, climate, season, cultivation and storage conditions |

Material properties carry through manufacturing where they remain relevant. Processing can change them. Mixing and recycling can alter composition, introduce contamination and weaken distinctive signs of origin. Storage and exposure can degrade stock before it is used.

Provenance has practical value. A knowledgeable craftsperson may recognise characteristics associated with a particular region, deposit or supplier. Recognition depends on surviving evidence and expertise. A recognisable regional material does not prove who made the finished object.

## 7. Geology, environment and resource supply

The distribution and quality of resources arise from the underlying environment. Sources can vary within a region. Players can learn to read the landscape, prospect for deposits and discover previously unknown resources.

- **Minerals and stone** follow geological formations and vary with the surrounding rock, depth and local conditions. A deposit can extend beyond its visible outcrop.
- **Forests** develop according to soil, rainfall, altitude and competition. Local conditions affect the timber available to craftspeople.
- **Farmland** changes through use. Soil fertility, moisture, weather and season influence agricultural production.
- **Resource depletion** changes what a location can supply. Extraction and land use have lasting consequences for the surrounding economy.

Uneven resources give settlements reasons to specialise and trade. A valuable formation can draw workers, merchants and political competition. Depletion can undermine the reason a settlement prospered.

## 8. Mining, excavation and structural consequences

Terrain can be excavated wherever local physical conditions allow. The same underlying rules support mines, quarries, trenches, cellars, foundations, siege tunnels and concealed routes.

- Geological layers affect the difficulty of excavation and the behaviour of exposed ground.
- Removing material changes the support available to the surrounding terrain and structures. Supports and load-bearing elements matter.
- Failures can produce underground cave-ins or surface subsidence. Excavating below a wall or building can affect the structure above.
- Water can enter underground spaces and flood workings. Terrain changes can connect previously separate spaces.
- Ventilation and hazardous underground gases matter. An accessible passage can still be unsafe to occupy.
- Excavations persist. An abandoned tunnel can remain a route, a hazard or a liability for a later occupant.

## 9. Server feasibility and simulation depth

The world must remain practical to operate as a persistent multiplayer service. This constrains every decision about physical detail.

- Give active interactions enough detail for individual choices to matter. A player working metal needs responsive control over the piece.
- Reduce unnecessary processing for distant, inactive or stored objects. A chest full of unused goods should not demand the same work as an occupied forge.
- Preserve consequential state across changes in simulation detail. A stored object retains its composition, flaws and exposure history wherever those affect its later condition.
- Allow consequential events to happen without an observer. Leaving the area cannot prevent a fire, halt a flood or make an unsupported tunnel safe.
- Keep shared outcomes consistent. Players observing the same workpiece, collapse or transfer of goods must agree on what happened.

The design commits to these outcomes while leaving the technical architecture open.

## 10. Character life, absence and succession

Characters age normally and can die permanently. Logging out does not stop ageing or remove the character from the world.

| Circumstance | World behaviour |
|---|---|
| Player logs out | The character physically sleeps, seeking their home or bed where possible |
| Someone breaks in | Noise can wake the sleeper, who may shout, flee or defend themselves under AI control |
| Absence lasts several days | The character resumes ordinary life as an AI villager within the household and community |
| Player returns while the character lives | Control resumes in the character's current circumstances, including changes in possessions, relationships and injuries |
| Character dies | Succession follows the heir or designated successor where available |
| No heir survives | The player can join a willing friend's family or begin again as a child in a village household |

Locked doors, family members, housemates, hired guards and the watch provide protection. A sufficiently quiet intrusion can still succeed. Killing a sleeper is a particularly serious crime and social taboo.

An inheritance claim does not move possessions. A body, a key and a locked house can all be in different places. If the sole key is lost, someone must recover it, pick the lock or force entry. Property remains in the world when a bloodline ends.

## 11. Speech, news and hospitality

Speech appears in temporary text bubbles above the speaker. Whispering, talking and yelling have different audible ranges. There is no scrollback. Anyone who needs a lasting account must preserve it separately.

News moves with actual travellers, including villagers, merchants, coaches and messengers. A closed road can isolate a settlement. Casual gossip can drift or grow in the telling. A written dispatch preserves the author's words even when the information has become outdated.

Inns emerge as meeting places because people gather there. Innkeepers remember shortages, work opportunities and visitors. They may share information for a drink or a tip. If an inn closes, conversation moves to markets, firesides and other gathering places.

Notice boards hold physical handwritten orders, messages and drawn wanted posters. People can read, copy or remove them. Travellers can rent a room with a physical key or sleep in a common area. Thin walls, keyholes and spare keys create opportunities for eavesdropping and betrayal.

## 12. Documents, authority and justice

Players and villagers write directly on physical documents using drawn handwriting. Wills, ledgers, charters, receipts and warrants exist as objects that can change hands, be altered, disappear or be destroyed.

Major transactions and privileges require presentation and handover of the appropriate document. Warehouse releases, gate passes, toll receipts and bounty claims depend on the paper reaching the relevant person. An intercepted bearer slip can let a thief collect the goods. Outside communication can coordinate people but cannot deliver a document.

NPC clerks and guards identify crude fakes. Convincing work using appropriate paper, ink, handwriting and seals can deceive them. A genuine document can also be used by a dishonest bearer.

Player-run trials can examine handwriting, wax seals, ledger entries, torn stubs and witness accounts. The watch and local authorities respond to observed conduct and testimony. Arrest, fines, exile and execution are possible in-world consequences. Vandalism, arson and attacks on sleepers fall within this system.

## 13. Guilds, trade and political authority

Founders sign a physical charter and register it with a village leader or lord. Registration can involve fees or a share of revenue. Registered guilds can acquire plots, display banners and compete for contracts.

Guild assets, shares and leadership succession depend on the charter and written records. A stolen ledger, altered will or destroyed charter can create a dispute over ownership or office.

Lords can grant exclusive local trading rights. Guilds can seek advantages through lobbying or bribery. A lord can revoke a charter or monopoly during its term, triggering a hearing. Enforcement can drive competing trade underground.

Players and villagers can also establish unregistered or criminal guilds. They can maintain their own physical ledgers and agreements. Concealed records remain potential evidence if discovered.

## 14. Wildlife, trolls and the frontier

Wild animals depend on food, habitat and prey. Predators follow migrating herds and can turn to livestock when prey becomes scarce. Overhunting in one place can create danger elsewhere.

Troll war bands seek food, shelter and plunder. Hunger or displacement can drive raids on farms and travellers. Territorial warlords can occupy bridges, mines and ruins, then expand from those positions.

Frontier settlements depend on maintained defences, garrisons and physical supply lines. Clearing an area creates an opportunity to hold it. If freight stops or defenders withdraw, wildlife and troll bands can reclaim territory. Winter and seasonal migration place fresh pressure on exposed settlements.

## 15. Faith, magic and standing stones

Players and villagers can preach, establish shrines, gather followers, collect tithes and invent rites. There is no compulsory central church. Rival faiths, cults and persecution can emerge through play.

Magic is rare, subtle and costly. Rituals can produce curses, small blessings, faint omens or glimpses of possible events. Costs can include blood, years of life, livestock, sanity or scarce relics. Ordinary witnesses may remain uncertain whether magic occurred.

A character who pays the cost at a standing stone can receive a private, ambiguous vision. The witness must decide how to interpret it and whom to tell. Other people must decide whether to believe them.

Fragments can be removed and entire stones transported to establish ritual sites elsewhere. Disturbing the stones drains the land around their original location. The environmental consequences remain there even after the stone has gone.
