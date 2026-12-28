"""How each player looks. Ratings live in the game, in Core/Roster.cs, under the same id."""

PLAYERS = [
    dict(id='Marcus', number=7, height=2.06, sex='male', muscle=0.80, weight=0.52, tall=0.55, face={'african': 1.0},
         skin='#6b4530', hair='buzz', hair_colour='#17110e', eyes='#4a2f1d', beard=0.75, shorts=-3.5, headband=True, accent='#f2f2ee',
         details={'chin/chin-width-incr': 0.4, 'head/head-rectangular': 0.4}),
    dict(id='Kai', number=3, height=1.80, sex='male', muscle=0.70, weight=0.42, tall=0.0, face={'asian': 0.6, 'african': 0.15, 'caucasian': 0.25},
         skin='#b07a52', hair='curly', hair_colour='#1d1411', eyes='#3d2817', shorts=-3.2,
         details={'head/head-oval': 0.5, 'nose/nose-scale-vert-decr': 0.2}),
    dict(id='Erik', number=11, height=1.98, sex='male', muscle=1.0, weight=0.60, tall=0.3, face={'caucasian': 1.0},
         skin='#dba583', hair='swept', hair_colour='#c39a57', eyes='#4f7fa6', beard=0.45, shorts=-3.5, glasses=True, brow=1.0, freckles=0.5,
         details={'head/head-square': 0.6, 'chin/chin-width-incr': 0.5, 'torso/torso-vshape-incr': 0.4}),
    dict(id='Leo', number=9, height=1.90, sex='male', muscle=0.74, weight=0.45, tall=0.1, face={'caucasian': 0.85, 'african': 0.15},
         skin='#c58d66', hair='short', hair_colour='#2b1c13', eyes='#5d4326', beard=0.85, shorts=-3.3, cap='front', accent='#f1efe8',
         details={'head/head-oval': 0.3, 'nose/nose-scale-vert-incr': 0.2}),
    dict(id='Maya', number=5, height=1.78, sex='female', muscle=0.72, weight=0.42, tall=0.0, face={'caucasian': 0.55, 'asian': 0.35, 'african': 0.1},
         skin='#bd8259', hair='tied', hair_colour='#2a1812', eyes='#4b321c', shorts=-1.9, headband=True, accent='#f4f1ea'),
    dict(id='Nina', number=14, height=1.90, sex='female', muscle=0.80, weight=0.46, tall=0.4, face={'african': 1.0},
         skin='#7b4f36', hair='tied', bun=True, hair_colour='#15100e', eyes='#3f2716', shorts=-1.9, accent='#ffd24a'),
]
