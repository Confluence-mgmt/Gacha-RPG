// The three directions: what each material number looks like. [color, metal 0..1, rough 0..1, hammered 0..1, light color, light strength]
export const LOOKS = {
  a: { style:0, line:3, ink:'#0A1118', paper:'#EEF2EC', pal:{
    bronze:['#D08A45',1,.26,.10], night:['#1D3A52',.35,.30,.03], steel:['#B9C6CE',1,.22,.06], wood:['#6B4128',0,.6,.35], leather:['#7A3F28',0,.55,.25],
    crystal:['#4FB6E8',.25,.08,0,'#1E6FB8',.45], red:['#C8342B',.25,.25,.02], green:['#3F9B63',.2,.3,.02], gold:['#F2BE5A',1,.18,.05], paper:['#E9DDBE',0,.7,.08], stone:['#6E7C86',0,.85,.16],
    skin:['#F1BC94',0,.6,0], molten:['#F27A45',.15,.24,.02,'#C2300A',.35], blue:['#2D62A8',.25,.28,.02], purple:['#7B4BB0',.25,.28,.02], bone:['#E8DFC8',0,.5,.1], roof:['#2F5E6E',.2,.45,.1], dark:['#1A222B',.7,.35,.15],
    white:['#F2F4EF',0,.4,0], teal:['#5DB5A4',.4,.4,.1], ember:['#FF9A3D',0,.5,0,'#FF6A14',2.6], leaf:['#5C8F4A',0,.6,.15], hair:['#8A4A30',0,.4,0], cloth:['#B8433A',0,.7,.1], glow:['#FFE2A0',0,.5,0,'#FFC060',2.2] } },
  b: { style:1, line:2.4, ink:'#22304E', paper:'#FBF4E2', pal:{
    bronze:['#D9A95A'], night:['#7C93B5'], steel:['#C9D6DE'], wood:['#B88D62'], leather:['#C08A60'], crystal:['#8CCDE6'], red:['#D8593F'], green:['#8DBB8A'], gold:['#EBC466'], paper:['#F7EBCB'], stone:['#C3C8C6'],
    skin:['#F6D3B4'], molten:['#D9502F'], blue:['#7FA9D6'], purple:['#A792C9'], bone:['#F3E9D2'], roof:['#86B4BC'], dark:['#54658A'], white:['#FFFDF5'], teal:['#7FBDB6'], ember:['#EE8A4A',0,.5,0,'#E86A30',.8], leaf:['#A3BF82'], hair:['#A9735A'], cloth:['#D8705A'], glow:['#FBE3A0',0,.5,0,'#FFDf90',.6] } },
  c: { style:2, line:5, ink:'#1B1F4A', paper:'#FFF6DF', pal:{
    bronze:['#FFB52E'], night:['#2C4FB0'], steel:['#D6ECF5'], wood:['#C9743A'], leather:['#D9743C'], crystal:['#3FD0F2'], red:['#F2412E'], green:['#28B463'], gold:['#FFCF33'], paper:['#FFF0CC'], stone:['#A9B8D8'],
    skin:['#FFD0A6'], molten:['#FF6A2B'], blue:['#2E7BF0'], purple:['#9A4FE0'], bone:['#FFF3D9'], roof:['#F2557B'], dark:['#39407E'], white:['#FFFFFF'], teal:['#12BFB2'], ember:['#FF8A1F',0,.5,0,'#FF7A10',.8], leaf:['#5CCB5F'], hair:['#B3563A'], cloth:['#F2557B'], glow:['#FFE873',0,.5,0,'#FFE060',.6] } },
};
