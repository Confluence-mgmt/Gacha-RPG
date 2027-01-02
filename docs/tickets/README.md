# Ticket index

One line per ticket. Only the orchestrator changes it. Workers read their own ticket, not this file.
States: `todo`, `in flight`, `review`, `approved <commit>`, `merged`, `parked`.
`scripts/lint_project.py` checks that the index and the files agree and that no two tickets that can run together own the same file.

| Ticket | Name | Lane | Blocked by | State |
|---|---|---|---|---|
| T-001 | Format and secret scan | parallel | none | merged |
| T-002 | Config: schemas, loader, validator | parallel | none | merged |
| T-003 | Sim core: ticks, random, hash | parallel | none | merged |
| T-004 | Server: login and safe requests | parallel | none | merged |
| T-005 | Strings: names and text | parallel | none | merged |
| T-006 | Unity project and four scenes | serial | T-003, T-004, T-064 | merged |
| T-007 | Boot: log in and show a server value | serial | T-005, T-006 | merged |
| T-008 | Phone builds: TestFlight and Android | serial | T-007, T-173, T-202, T-211, T-228 | todo |
| T-009 | Server on AWS | serial | T-004 | todo |
| T-010 | Agent test A: build info panel | parallel | T-007 | merged |
| T-011 | Agent test B: comfort settings | parallel | T-007 | merged |
| T-012 | Movement and reach | parallel | T-002, T-003 | merged |
| T-013 | Damage, critical and elements | parallel | T-002, T-003 | merged |
| T-014 | Gauge and yellow orbs | parallel | T-002, T-003 | merged |
| T-015 | Break and the boss gauge | parallel | T-002, T-003 | merged |
| T-016 | Status effects, buffs, barriers | parallel | T-002, T-003 | merged |
| T-017 | Auto play rules | parallel | T-002, T-003 | merged |
| T-018 | The whole battle | serial | T-012, T-013, T-014, T-015, T-016, T-017 | merged |
| T-019 | First fight content and balance bot | serial | T-018, T-053 | merged |
| T-020 | Battle on screen, placeholder shapes | serial | T-007, T-019, T-038 | merged |
| T-021 | Battle screen: controls and overlay (D04) | serial | T-020, T-040 | merged |
| T-022 | Same battle on phones and server | serial | T-009, T-020, T-052 | todo |
| T-023 | Impact: pause, shake, flash, cut-in, sound (D04) | serial | T-021 | merged |
| T-024 | Playtest build | serial | T-173, T-022, T-023, T-213 | todo |
| T-025 | Style guide with three directions | parallel | none | parked |
| T-026 | Art tools: clips from approved stills | parallel | none | merged |
| T-027 | Art tools: cut out, check, pack | parallel | none | merged |
| T-028 | Frame player and ArtLab | parallel | T-007, T-037 | merged |
| T-029 | Effects kit for five elements | parallel | T-028, T-023 | merged |
| T-030 | Master character: Kaeda, still and trial | serial | T-036, T-094 | merged |
| T-031 | Master character: Kaeda, all actions | serial | T-030, T-028, T-212, T-263 | todo |
| T-032 | Second unit: Maren | parallel | T-031, T-041, T-253 | todo |
| T-033 | Fire Giant Boss art | parallel | T-031, T-041 | todo |
| T-034 | Art gate: real art in the real fight | serial | T-024, T-029, T-032, T-033, T-076 | todo |
| T-035 | Take out Agent Sprite Forge | serial | none | merged |
| T-036 | Our own art client (D05) | parallel | T-035 | merged |
| T-037 | Retiming and pose checks (D05) | parallel | T-027 | merged |
| T-038 | Screen capture and check tools | parallel | none | merged |
| T-039 | Three directions in the engine (D02) | serial | T-006, T-038, T-054 | parked |
| T-040 | Tokens, parts, gallery (D03) | serial | T-006, T-038, T-054 | merged |
| T-041 | Outline test (D06) | parallel | T-030 | merged |
| T-042 | Wallet, ledger and what a player holds | serial | T-002, T-004, T-053 | merged |
| T-043 | Unit box, equipment box and mailbox | serial | T-042 | merged |
| T-044 | Growing a unit | parallel | T-043 | merged |
| T-045 | Equipment: wear, enhance, craft | parallel | T-043 | merged |
| T-046 | Summon: banners, guarantee, choice | parallel | T-043 | merged |
| T-047 | Drops and Luck | parallel | T-043 | merged |
| T-048 | Energy, login rewards and missions | parallel | T-043 | merged |
| T-049 | Economy simulator | serial | T-044, T-045, T-046, T-047, T-048, T-055 | merged |
| T-050 | Raid room on the server | serial | T-047, T-048, T-052, T-065 | merged |
| T-051 | A thousand rooms of bots | parallel | T-050 | merged |
| T-052 | Server checks every battle: the server half | parallel | T-018, T-043 | merged |
| T-053 | One MessagePack for config and server | serial | T-002 | merged |
| T-054 | Four gaps in the screen check | parallel | T-038 | merged |
| T-055 | Everything countable in the config | serial | T-019, T-044, T-045, T-048 | merged |
| T-056 | Friends and guilds | parallel | T-043 | merged |
| T-057 | Arena on the server | parallel | T-052 | merged |
| T-058 | Stages, unlocks and the first session | parallel | T-046, T-052 | merged |
| T-059 | Public raid matchmaking | parallel | T-050, T-056, T-062 | merged |
| T-060 | Shops and events | parallel | T-043, T-048 | merged |
| T-061 | Weekly Raid | parallel | T-050, T-056 | merged |
| T-062 | Age band, regions, export and deletion | parallel | T-043 | merged |
| T-063 | Admin page | parallel | T-043 | merged |
| T-064 | The log test only asks for names that Unity can print | parallel | none | merged |
| T-065 | A change that has begun runs to its end | serial | T-046, T-048 | merged |
| T-066 | Arts Chain in the fight | serial | T-018 | merged |
| T-067 | A battle uses everything the player has | serial | T-045, T-047, T-052, T-055, T-058, T-060 | merged |
| T-068 | Limits for reading and for stuck changes | serial | T-065 | merged |
| T-069 | Features that are not unlocked refuse | serial | T-050, T-055, T-056, T-057, T-058, T-067, T-075, T-085, T-087, T-088, T-143 | merged |
| T-070 | Arena defenders play their own auto rules | serial | T-055, T-057, T-067, T-069, T-133 | merged |
| T-071 | Arena ranking | parallel | T-055, T-057, T-062, T-063, T-070 | merged |
| T-072 | The check runs in parts | serial | none | merged |
| T-073 | Unity runs after every change to the app | serial | T-006 | merged |
| T-074 | An old app is told to update before a battle | serial | T-050, T-071 | merged |
| T-075 | Players go up a rank | serial | T-050, T-055, T-067 | merged |
| T-076 | The look, second round, with real art | serial | T-021, T-040 | merged |
| T-077 | Menu frame and Home | serial | T-007, T-040 | merged |
| T-078 | From the map to the result | parallel | T-021, T-055, T-077 | merged |
| T-079 | Units, equipment and growing | parallel | T-077 | merged |
| T-080 | Summon | parallel | T-028, T-077 | merged |
| T-081 | Shop, menu, friends and town | parallel | T-077 | merged |
| T-082 | Raid, arena and rooms | parallel | T-050, T-057, T-061, T-085, T-077, T-078 | merged |
| T-083 | Real pictures out of Unity | serial | T-040 | merged |
| T-084 | Selling items | parallel | T-048, T-055 | merged |
| T-085 | What the raid screens still need from the server | serial | T-050, T-055, T-059, T-061, T-086 | merged |
| T-086 | One database connection at a time | parallel | none | merged |
| T-087 | Several breaks in one tap | parallel | T-055, T-086 | merged |
| T-088 | Raids hold on a bad mobile line | parallel | T-051, T-085, T-086 | merged |
| T-089 | The first start, and the start after a deletion | serial | T-081 | merged |
| T-090 | The file with my data really reaches me | serial | T-081, T-089 | merged |
| T-091 | A real list of words for names | parallel | T-055 | merged |
| T-092 | A closed app goes on with the same fight | parallel | T-078, T-023 | merged |
| T-093 | No file that every ticket has to change | serial | T-055, T-085, T-087, T-091 | merged |
| T-094 | Art tools for key poses in pixels | parallel | T-036, T-037 | merged |
| T-095 | Enough crystals for a free player, every month | parallel | T-049, T-085 | merged |
| T-096 | Word lists: what the last review left over | parallel | T-091, T-093 | merged |
| T-097 | The Unity licence always comes back | parallel | T-073 | merged |
| T-098 | First start: what the last review left over | parallel | T-089, T-029 | merged |
| T-099 | The full test of the app is green | parallel | T-079, T-097 | merged |
| T-100 | What the app keeps on the phone is private | serial | T-090, T-092 | merged |
| T-101 | A page that was left by going forward does nothing more | parallel | T-090, T-099 | merged |
| T-102 | The full test of the app: what the review of T-099 left over | parallel | T-099 | merged |
| T-103 | The price list for real money | parallel | none | merged |
| T-104 | Crystals owed after a refund | serial | none | merged |
| T-105 | The book of purchases | serial | T-103 | merged |
| T-106 | Purchases of Apple are checked | parallel | T-105 | merged |
| T-107 | Purchases of Google are checked | parallel | T-105 | merged |
| T-108 | A refund takes back what it gave | serial | T-104, T-105 | merged |
| T-109 | The stores' notices reach us | serial | T-106, T-107, T-108 | merged |
| T-110 | Monthly Card and Starter Pack | parallel | T-105, T-108 | merged |
| T-111 | A pull bought directly with money | parallel | T-105, T-108 | merged |
| T-112 | Purchases on the admin page | parallel | T-105, T-108 | merged |
| T-113 | The app's side of a purchase | parallel | T-105 | merged |
| T-114 | The shop for real money on screen | parallel | T-110, T-111, T-113 | merged |
| T-115 | Spending limit and my purchases | parallel | T-105, T-108, T-113 | merged |
| T-116 | Link an account and get it back on a new phone: server | serial | none | merged |
| T-117 | Two accounts, one login: server | serial | T-116 | merged |
| T-118 | Deleting a linked account: server | parallel | T-116, T-150 | merged |
| T-119 | "Move the account" and "I already have an account" | serial | T-098, T-100, T-116, T-117, T-118 | merged |
| T-120 | Native sign-in with Apple and Google | parallel | T-116 | merged |
| T-121 | Unity's purchasing package behind our interface | serial | T-113 | todo |
| T-122 | Apple's sandbox: a real purchase and a real refund | serial | T-008, T-009, T-109, T-114, T-121 | todo |
| T-123 | Google's test purchases: a real purchase and a real refund | serial | T-173, T-009, T-109, T-114, T-121 | todo |
| T-124 | Real sign-in on both platforms | serial | T-008, T-009, T-118, T-119, T-120, T-150, T-168 | todo |
| T-125 | The web page for deleting an account | serial | T-009, T-118, T-124 | todo |
| T-126 | Age signals of the stores | serial | T-109, T-122, T-123 | todo |
| T-127 | Open the shop | serial | T-183, T-184, T-112, T-115, T-122, T-123, T-124, T-125, T-126, T-204 | todo |
| T-128 | Words for effects that the fight already knows | serial | T-143 | merged |
| T-129 | Effects with a condition | serial | T-128, T-156 | merged |
| T-130 | Things that happen by themselves | serial | T-129 | merged |
| T-131 | The burning state | serial | T-130, T-156 | merged |
| T-132 | Faster items | serial | T-131, T-098, T-156 | merged |
| T-133 | Strength that grows | serial | T-132, T-156, T-176 | merged |
| T-134 | The kits of the first ten heroes | serial | T-128, T-129, T-130, T-131, T-132, T-133, T-136, T-140, T-143, T-144, T-146, T-147, T-156, T-165, T-175, T-180, T-185, T-188 | merged |
| T-135 | The fight shows what the kits do | parallel | T-131, T-133 | merged |
| T-136 | Heroes come through a portal, and no bells | serial | T-076, T-138 | merged |
| T-137 | Every pixel of a figure is the same size | serial | T-029, T-030, T-082 | merged |
| T-138 | A summon is shown once, and no news gets lost | parallel | T-101 | merged |
| T-139 | Story scenes that can be skipped | parallel | T-138 | merged |
| T-140 | The first three worlds get their names and lines | serial | T-139 | merged |
| T-141 | The bosses of the first three worlds fight like themselves | serial | T-134, T-140, T-156, T-226, T-284 | todo |
| T-142 | The Burning Gate is painted | parallel | T-034, T-137, T-140, T-241 | todo |
| T-143 | The launch ends at Awakened | serial | none | merged |
| T-144 | The banner of one hero | serial | T-133, T-136, T-143, T-169 | merged |
| T-145 | Growth that lasts until the next step | serial | T-134, T-144, T-267 | todo |
| T-146 | The power budget is a file and a check | serial | T-144 | merged |
| T-147 | Four reference heroes and eight reference fights | serial | T-146, T-156 | merged |
| T-148 | The page that watches strength | serial | T-074, T-116, T-143, T-146, T-193 | todo |
| T-149 | Old heroes are raised, on a public calendar | serial | T-069, T-134, T-145, T-147, T-182, T-184, T-192, T-212, T-218, T-225, T-242, T-245, T-279, T-280 | todo |
| T-150 | A way back after a link was taken off | serial | T-116 | merged |
| T-151 | The check runs in more parts | parallel | none | merged |
| T-152 | Proof for the art tools that make the figures | parallel | T-030 | merged |
| T-153 | A word while the line is lost in a fight together | serial | T-082, T-134, T-135, T-137, T-180, T-191, T-193, T-198, T-207, T-214, T-221, T-224, T-230, T-236, T-241, T-248, T-252, T-258, T-274, T-261, T-285 | todo |
| T-154 | The check guards itself | parallel | T-151 | merged |
| T-155 | The way of motion, written down and kept | parallel | T-030 | merged |
| T-156 | Abilities get the time they need | serial | T-128, T-155 | merged |
| T-157 | The score sheet of an ability: reader and clock | parallel | T-155 | merged |
| T-158 | The packer writes sheets, effects and enemy drawings | parallel | T-152, T-155 | merged |
| T-159 | The body on its path | serial | T-137, T-157, T-158 | merged |
| T-160 | Painted effects for abilities | serial | T-029, T-157, T-158 | merged |
| T-161 | Camera, darkness and the dark enemy at a hit | serial | T-029, T-098, T-157, T-167 | merged |
| T-162 | Three showcases, each a step above the last | serial | T-161 | merged |
| T-163 | The enemy takes part | parallel | T-159 | merged |
| T-164 | A player has a name: server | serial | T-117 | merged |
| T-165 | Choosing a name: screen | serial | T-164, T-136 | merged |
| T-166 | The unit page says what the new effects do | serial | T-133, T-134, T-137, T-149, T-153, T-192, T-212, T-218, T-225, T-241, T-245, T-252, T-279, T-280, T-285 | todo |
| T-167 | The check is short again | serial | T-029 | merged |
| T-168 | Support ends a login on the admin page | parallel | T-150 | merged |
| T-169 | The summon runs from the tab to the result in Unity | serial | T-167 | merged |
| T-170 | The picture tool refuses what the north star forbids | serial | T-158 | merged |
| T-171 | The mannequin: we pose the body before a model paints | parallel | none | merged |
| T-172 | The judges of pictures pass an exam | parallel | none | merged |
| T-173 | The first Android build | serial | none | merged |
| T-174 | A bad name can be reported | serial | T-164 | merged |
| T-175 | The button that reports a name | parallel | T-165, T-174 | merged |
| T-176 | No hero can break the game by a line in the config | serial | T-131, T-132 | merged |
| T-177 | A bad name cannot hide | parallel | T-174, T-175 | merged |
| T-178 | A tick costs a fifth less | serial | T-070, T-133 | merged |
| T-179 | The fire of film 7, as strong as there | serial | T-160, T-162, T-163 | merged |
| T-180 | What an item says is what it does | serial | T-135 | merged |
| T-181 | The pictures of the Unity run cost less time | serial | T-115 | merged |
| T-182 | Small gaps from the reviews are closed | serial | T-133, T-176, T-177 | merged |
| T-183 | Loose ends of the packs and the limit, before the shop opens | serial | T-109, T-110, T-111, T-112, T-114, T-115 | merged |
| T-184 | The banner keeps what it promises | serial | T-144, T-146 | merged |
| T-185 | The power counter counts what the fight does | serial | T-146 | merged |
| T-186 | Apple tells us when somebody ends a login | serial | T-109 | merged |
| T-187 | The page of the arena ranking | serial | T-071 | merged |
| T-188 | The sentences of items, second look | serial | T-180 | merged |
| T-189 | The first twelve minutes on screen | serial | none | merged |
| T-190 | Again and next, by themselves | parallel | none | merged |
| T-191 | Play with strangers, and borrow a hero | parallel | none | merged |
| T-192 | Auto plays the way I like | parallel | none | merged |
| T-193 | One more try after a defeat | serial | T-074, T-188, T-190, T-198, T-199, T-201, T-208, T-210, T-216, T-219, T-221, T-236, T-246, T-252, T-258, T-261, T-267, T-273, T-274 | todo |
| T-194 | News, and what runs just now | parallel | none | merged |
| T-195 | Options that do something, and help | parallel | none | merged |
| T-196 | The giants of Water and Dark, and their higher levels | serial | T-134, T-141, T-145, T-284 | todo |
| T-197 | The menus sound | parallel | T-189, T-194, T-195 | merged |
| T-198 | The Arts Chain is counted loudly | serial | T-188 | merged |
| T-199 | Every changed rule of the fight is noticed | serial | T-074 | merged |
| T-200 | The ranking page looks like ours | parallel | T-187 | merged |
| T-201 | Loose ends from the reviews of T-186 and T-199 | serial | T-183, T-186, T-199 | merged |
| T-202 | The last check of the app names what it finds | parallel | T-173 | merged |
| T-203 | Room for new pictures in the Unity run | parallel | T-181 | merged |
| T-204 | Refunds again and again, before the shop opens | serial | T-183 | merged |
| T-205 | The server's check has room again | parallel | none | merged |
| T-206 | The menus, second look | serial | T-189, T-192, T-195, T-200, T-205, T-215, T-227, T-234 | merged |
| T-207 | Two players fight together, and the test is sure of it | parallel | T-191 | merged |
| T-208 | The Arts Chain, second look | serial | T-198 | merged |
| T-209 | The app's check has room again | parallel | T-205 | merged |
| T-210 | Unity is green again, and says no sooner than we do | parallel | T-192, T-194 | merged |
| T-211 | The whole game in BlueStacks | serial | T-202, T-210 | merged |
| T-212 | The ten heroes stand in the app as they are | parallel | none | merged |
| T-213 | A robot plays the first days before a person does | serial | T-134, T-189, T-210, T-228 | merged |
| T-214 | A place in every fight | parallel | none | merged |
| T-215 | The painted heroes in the menus | parallel | none | merged |
| T-216 | Each place has its own banner | serial | T-189, T-210 | merged |
| T-217 | Cut-ins with our heroes | serial | T-179, T-215, T-239 | merged |
| T-218 | Figures on lit platforms | serial | T-212, T-215, T-235 | merged |
| T-219 | Loot, the way, and clear numbers in the fight | serial | T-208 | merged |
| T-220 | Summoning and the raid are events | serial | T-215, T-216, T-217, T-257 | merged |
| T-221 | I see that my hits feed the Arts | serial | T-219, T-230, T-236, T-257 | merged |
| T-222 | Heavy blows hold the scene | serial | T-179, T-217, T-239, T-257, T-258, T-264 | todo |
| T-223 | Chests that open | serial | T-206, T-235 | merged |
| T-224 | The giant can be fought alone, and rooms get a healer | parallel | none | merged |
| T-225 | The pages for growing say what is true | serial | T-134, T-212, T-215, T-218, T-235 | merged |
| T-226 | A reason to come back tomorrow | serial | T-134, T-145, T-189, T-237, T-267, T-276, T-284 | todo |
| T-227 | The Auto page is readable in Unity | serial | none | merged |
| T-228 | The app is handed over when only harmless neighbours look like a key | serial | T-211 | merged |
| T-229 | The server's check has room again | parallel | T-209 | merged |
| T-230 | The cards, the gauge and the item buttons of the fight | serial | T-219 | merged |
| T-231 | The pass | serial | T-216, T-226 | todo |
| T-232 | Expedition | serial | T-216, T-226 | todo |
| T-233 | Everything an artist, a sound designer and a voice studio need | serial | T-218, T-230 | merged |
| T-234 | What the robot found in the first days | serial | none | merged |
| T-235 | After a defeat the game shows how to grow | serial | T-219, T-234 | merged |
| T-236 | Two tests that fail by themselves | serial | none | merged |
| T-237 | The way on after the first wall | serial | T-216, T-235 | merged |
| T-238 | The robot checks the balances, a lost line and the way out | serial | T-213, T-235 | merged |
| T-239 | Painted fire: the flash guard counts it right, and a room of four stays light | serial | T-179 | merged |
| T-240 | The second hero moves and burns like Kaeda: the test that decides the way | serial | T-239 | merged |
| T-241 | The enemies are drawn: no more orange stand-ins | serial | T-163 | merged |
| T-242 | After a lost line the team's power comes back | serial | T-206, T-218, T-225, T-238 | merged |
| T-243 | The game answers at once and never stutters the first time | parallel | none | merged |
| T-244 | Items look like themselves | serial | none | merged |
| T-245 | The page of a hero tells who the hero is | serial | T-244, T-265, T-267, T-276 | merged |
| T-246 | The way to a fight looks like an adventure | serial | none | merged |
| T-247 | Home and the first sight invite me in | serial | none | merged |
| T-248 | Other players have a face | serial | T-265, T-272, T-279 | todo |
| T-249 | The town and the shop are places | serial | none | merged |
| T-250 | A calmer kit: what matters stands out | serial | none | merged |
| T-251 | Menus answer sooner and move in one piece | serial | none | merged |
| T-252 | A boss arrives, an enemy bursts, a wave rolls in | serial | T-241, T-221, T-223, T-253, T-258, T-264, T-274, T-261, T-285 | todo |
| T-253 | Maren fights with her own moves in the app | serial | T-240, T-241, T-258, T-264 | todo |
| T-254 | The real app is played from the first tap, filmed and heard | serial | none | in flight |
| T-255 | No dead end in the first session | serial | none | merged |
| T-256 | The same work, without the waste | parallel | none | merged |
| T-257 | Real sound for the first ten minutes | serial | none | merged |
| T-258 | An Arts answers at once and owns the glass | serial | T-217, T-221 | merged |
| T-259 | Every hero really moves | serial | T-258 | merged |
| T-260 | Seven heroes get drawn poses | serial | T-240, T-259 | merged |
| T-261 | Items are painted | serial | none | merged |
| T-262 | A look of her own for Veska | serial | none | in flight |
| T-263 | Kaeda has three paintings of her own | serial | T-171, T-217, T-265 | merged |
| T-264 | An Arts looks finished | serial | T-258, T-259, T-269 | in flight |
| T-265 | Clean cut-outs | serial | T-218, T-230, T-246, T-247, T-249 | merged |
| T-266 | The first ten minutes without what a player trips over | serial | T-254, T-265 | merged |
| T-267 | Everything that is open early gives a new player something | serial | T-250, T-266 | merged |
| T-268 | No gap in the fast check | serial | none | merged |
| T-269 | Unity's run is whole again and quick | serial | none | merged |
| T-270 | The first swipe after the card counts | serial | T-266 | merged |
| T-271 | The town, and the length of a summon | serial | T-250, T-267 | merged |
| T-272 | The pages Unity really draws | serial | none | merged |
| T-273 | The pages are light and full | serial | T-250, T-271, T-276 | merged |
| T-274 | A win feels like a win | serial | T-223 | merged |
| T-275 | No picture too many, and a heavy hit weighs | serial | T-270, T-264 | merged |
| T-276 | The summon page shows him at once, and small finds of the fourth build | serial | none | merged |
| T-277 | A trial of paid sounds | serial | none | merged |
| T-278 | No tap on Home is lost | serial | T-250 | merged |
| T-281 | Small finds of the first play | serial | T-278 | merged |
| T-280 | Quiet pages are full, and a button says when it rests | serial | T-245, T-273, T-279 | merged |
| T-282 | Surfaces that shine | serial | none | in flight |
| T-279 | Tall phones | serial | T-273, T-245, T-274 | merged |
| T-283 | Every thing shows its own picture, in every list | serial | T-261, T-279 | merged |
| T-284 | Every stage is a fight of its own | serial | T-267 | in flight |
| T-285 | Each fight stands where the story says | serial | T-264 | todo |
